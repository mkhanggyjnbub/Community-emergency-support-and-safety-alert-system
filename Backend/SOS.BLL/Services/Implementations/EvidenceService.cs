using System.Text.RegularExpressions;
using SOS.BLL.Mappings;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.BLL.DTOs.Evidence;
using SOS.BLL.Exceptions;

namespace SOS.BLL.Services.Implementations;

public sealed class EvidenceService : IEvidenceService
{
    private const int MaximumFailedAttempts = 5;
    private const int MaximumAttachmentCount = 5;
    private const long MaximumFileSizeBytes = 20 * 1024 * 1024;
    private static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(15);
    private static readonly Regex PinPattern = new("^[0-9]{6}$", RegexOptions.CultureInvariant);
    private static readonly Regex BcryptHashPattern = new(
        "^\\$2[aby]\\$[0-9]{2}\\$.{53}$",
        RegexOptions.CultureInvariant);
    private readonly IEvidenceRepository _repository;
    private readonly IEvidenceFileStorage _fileStorage;
    private readonly IPasswordHasher _passwordHasher;

    public EvidenceService(
        IEvidenceRepository repository,
        IEvidenceFileStorage fileStorage,
        IPasswordHasher passwordHasher)
    {
        _repository = repository;
        _fileStorage = fileStorage;
        _passwordHasher = passwordHasher;
    }

    public async Task<EvidenceAccessStatusResponse> GetAccessStatusAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        ValidateUserId(userId);
        return ToAccessStatus(await _repository.GetPasswordAsync(userId, cancellationToken));
    }

    public async Task<EvidenceAccessStatusResponse> CreatePinAsync(CreateEvidencePinRequest request, CancellationToken cancellationToken = default)
    {
        ValidateUserId(request.UserId);
        ValidatePin(request.Pin);
        if (!string.Equals(request.Pin, request.ConfirmPin, StringComparison.Ordinal))
            throw new ArgumentException("PIN confirmation does not match.");
        if (!await _repository.UserExistsAsync(request.UserId, cancellationToken))
            throw new KeyNotFoundException();
        var password = await _repository.GetPasswordAsync(request.UserId, cancellationToken);
        if (password is not null && IsBcryptHash(password.PasswordHash))
            throw new InvalidOperationException("An evidence PIN already exists.");

        var isNewPassword = password is null;
        password ??= new EvidencePassword
        {
            UserId = request.UserId,
        };
        password.PasswordHash = _passwordHasher.Hash(request.Pin);
        password.IsEnabled = true;
        password.FailedAttemptCount = 0;
        password.LockedUntil = null;
        password.UpdatedAt = DateTime.UtcNow;
        if (isNewPassword)
            await _repository.AddPasswordAsync(password, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);
        return ToAccessStatus(password);
    }

    public async Task<EvidencePinVerificationResponse> ChangePinAsync(
        ChangeEvidencePinRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateUserId(request.UserId);
        ValidatePin(request.CurrentPin);
        ValidatePin(request.NewPin);
        if (!string.Equals(request.NewPin, request.ConfirmNewPin, StringComparison.Ordinal))
            throw new ArgumentException("New PIN confirmation does not match.");

        var password = await _repository.GetPasswordAsync(request.UserId, cancellationToken);
        if (password is null || !IsBcryptHash(password.PasswordHash))
            throw new InvalidOperationException("Create an evidence PIN first.");

        var verification = await VerifyPasswordAsync(
            password,
            request.CurrentPin,
            requireEnabled: false,
            cancellationToken);
        if (!verification.IsValid) return verification;
        if (string.Equals(request.CurrentPin, request.NewPin, StringComparison.Ordinal))
            throw new ArgumentException("New PIN must be different from current PIN.");

        password.PasswordHash = _passwordHasher.Hash(request.NewPin);
        password.FailedAttemptCount = 0;
        password.LockedUntil = null;
        password.UpdatedAt = DateTime.UtcNow;
        await _repository.SaveChangesAsync(cancellationToken);
        return new EvidencePinVerificationResponse(true, null);
    }

    public async Task<EvidencePinVerificationResponse> SetAccessAsync(SetEvidenceAccessRequest request, CancellationToken cancellationToken = default)
    {
        ValidateUserId(request.UserId);
        var password = await _repository.GetPasswordAsync(request.UserId, cancellationToken);
        if (password is null)
        {
            if (request.IsEnabled) throw new InvalidOperationException("Create an evidence PIN first.");
            return new EvidencePinVerificationResponse(true, null);
        }

        if (!request.IsEnabled)
        {
            password.IsEnabled = false;
            password.UpdatedAt = DateTime.UtcNow;
            await _repository.SaveChangesAsync(cancellationToken);
            return new EvidencePinVerificationResponse(true, password.LockedUntil);
        }

        var verification = await VerifyPasswordAsync(password, request.Pin, false, cancellationToken);
        if (verification.IsValid)
        {
            password.IsEnabled = true;
            password.UpdatedAt = DateTime.UtcNow;
            await _repository.SaveChangesAsync(cancellationToken);
        }
        return verification;
    }

    public async Task<EvidencePinVerificationResponse> VerifyPinAsync(VerifyEvidencePinRequest request, CancellationToken cancellationToken = default)
    {
        ValidateUserId(request.UserId);
        var password = await _repository.GetPasswordAsync(request.UserId, cancellationToken);
        return password is null
            ? new EvidencePinVerificationResponse(false, null)
            : await VerifyPasswordAsync(password, request.Pin, true, cancellationToken);
    }

    public async Task<EvidenceFileUploadResult> UploadFileAsync(
        Guid userId,
        string pin,
        Stream content,
        string fileName,
        string? contentType,
        long fileSizeBytes,
        CancellationToken cancellationToken = default)
    {
        await EnsureAuthorizedAsync(userId, pin, cancellationToken);
        if (fileSizeBytes is <= 0 or > MaximumFileSizeBytes)
            throw new ArgumentException("File size must be between 1 byte and 20 MB.");
        if (string.IsNullOrWhiteSpace(fileName))
            throw new ArgumentException("A file name is required.");

        var storedFile = await _fileStorage.UploadAsync(
            userId,
            content,
            fileName,
            contentType,
            fileSizeBytes,
            cancellationToken);
        return new EvidenceFileUploadResult(
            storedFile.FileName,
            storedFile.FileSizeBytes,
            storedFile.MediaType);
    }

    public async Task<EvidenceFileDownloadResult?> DownloadFileAsync(
        Guid userId,
        string pin,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        await EnsureAuthorizedAsync(userId, pin, cancellationToken);
        var storedFile = await _fileStorage.DownloadAsync(userId, fileName, cancellationToken);
        return storedFile is null
            ? null
            : new EvidenceFileDownloadResult(storedFile.Bytes, storedFile.ContentType);
    }

    public async Task DeleteUploadedFileAsync(
        Guid userId,
        string pin,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        await EnsureAuthorizedAsync(userId, pin, cancellationToken);
        if (await _repository.EvidenceFileReferencedAsync(userId, fileName, cancellationToken))
            throw new InvalidOperationException("The file is already attached to evidence.");
        await _fileStorage.DeleteAsync(userId, fileName, cancellationToken);
    }

    public async Task<IReadOnlyList<EvidenceResponse>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        ValidateUserId(userId);
        return (await _repository.GetActiveAsync(userId, cancellationToken))
            .Select(evidence => evidence.ToListResponse())
            .ToList();
    }

    public async Task<EvidenceDetailResponse> GetDetailAsync(Guid userId, Guid evidenceGroupId, string pin, CancellationToken cancellationToken = default)
    {
        await EnsureAuthorizedAsync(userId, pin, cancellationToken);
        var versions = await _repository.GetGroupAsync(userId, evidenceGroupId, cancellationToken);
        var active = versions.SingleOrDefault(version => version.VersionStatus == "ACTIVE")
            ?? throw new KeyNotFoundException();
        return new EvidenceDetailResponse(
            active.ToResponse(),
            versions.Select(evidence => evidence.ToResponse()).ToList());
    }

    public async Task<EvidenceResponse> CreateAsync(CreateEvidenceRequest request, CancellationToken cancellationToken = default)
    {
        await EnsureAuthorizedAsync(request.UserId, request.Pin, cancellationToken);
        ValidateClientRequestId(request.ClientRequestId);
        var existing = await _repository.GetByIdAsync(
            request.UserId,
            request.ClientRequestId,
            cancellationToken);
        if (existing is not null)
            return existing.ToResponse();
        await ValidateEvidenceAsync(request.UserId, request.SosRequestId, request.EvidenceTitle, request.Attachments, cancellationToken);
        var evidenceId = request.ClientRequestId;
        var entity = CreateEntity(
            evidenceId,
            evidenceId,
            request.UserId,
            request.SosRequestId,
            request.EvidenceTitle,
            request.Description,
            request.Attachments);
        entity.VersionNumber = 1;
        var outcome = await _repository.TryAddEvidenceAsync(entity, cancellationToken);
        if (outcome.Existing is not null) return outcome.Existing.ToResponse();
        if (outcome.RetryAfterSeconds is { } retryAfterSeconds)
            throw new EvidenceRateLimitException(retryAfterSeconds);
        return entity.ToResponse();
    }

    public async Task<EvidenceResponse> UpdateAsync(Guid evidenceGroupId, UpdateEvidenceRequest request, CancellationToken cancellationToken = default)
    {
        await EnsureAuthorizedAsync(request.UserId, request.Pin, cancellationToken);
        ValidateClientRequestId(request.ClientRequestId);
        var existing = await _repository.GetByIdAsync(
            request.UserId,
            request.ClientRequestId,
            cancellationToken);
        if (existing is not null)
        {
            if (existing.EvidenceGroupId != evidenceGroupId)
                throw new InvalidOperationException(
                    "The client request ID belongs to another evidence group.");
            return existing.ToResponse();
        }
        var current = (await _repository.GetGroupAsync(
                request.UserId,
                evidenceGroupId,
                cancellationToken))
            .FirstOrDefault(evidence =>
                string.Equals(evidence.VersionStatus, "ACTIVE", StringComparison.OrdinalIgnoreCase));
        if (current is null) throw new KeyNotFoundException();
        if (current.SosRequestId is not null &&
            (request.SosRequestId != current.SosRequestId ||
             !AttachmentsMatch(current.Attachments, request.Attachments)))
            throw new InvalidOperationException(
                "Files captured for SOS evidence cannot be changed or removed.");
        await ValidateEvidenceAsync(request.UserId, request.SosRequestId, request.EvidenceTitle, request.Attachments, cancellationToken);
        var entity = CreateEntity(
            request.ClientRequestId,
            evidenceGroupId,
            request.UserId,
            request.SosRequestId,
            request.EvidenceTitle,
            request.Description,
            request.Attachments);
        return (await _repository.CreateVersionAsync(
            request.UserId, evidenceGroupId, entity, cancellationToken)).ToResponse();
    }

    private static bool AttachmentsMatch(
        ICollection<EvidenceAttachment> existing,
        IReadOnlyList<EvidenceAttachmentRequest> requested)
    {
        if (existing.Count != requested.Count) return false;
        var expected = existing.OrderBy(attachment => attachment.SortOrder).ToArray();
        var actual = requested.OrderBy(attachment => attachment.SortOrder).ToArray();
        for (var index = 0; index < expected.Length; index++)
        {
            if (!string.Equals(
                    expected[index].MediaType.Trim(),
                    actual[index].MediaType.Trim(),
                    StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(
                    expected[index].FileUrl.Trim(),
                    actual[index].FileUrl.Trim(),
                    StringComparison.Ordinal) ||
                expected[index].FileSizeBytes != actual[index].FileSizeBytes ||
                expected[index].CapturedAt != actual[index].CapturedAt ||
                expected[index].SortOrder != actual[index].SortOrder)
                return false;
        }
        return true;
    }

    public async Task<bool> DeleteAsync(Guid userId, Guid evidenceGroupId, string pin, CancellationToken cancellationToken = default)
    {
        await EnsureAuthorizedAsync(userId, pin, cancellationToken);
        return await _repository.SoftDeleteGroupAsync(userId, evidenceGroupId, DateTime.UtcNow, cancellationToken);
    }

    private async Task EnsureAuthorizedAsync(Guid userId, string pin, CancellationToken cancellationToken)
    {
        var result = await VerifyPinAsync(new VerifyEvidencePinRequest(userId, pin), cancellationToken);
        if (!result.IsValid) throw new UnauthorizedAccessException();
    }

    private async Task<EvidencePinVerificationResponse> VerifyPasswordAsync(EvidencePassword password, string? pin, bool requireEnabled, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        if (requireEnabled && !password.IsEnabled)
            return new EvidencePinVerificationResponse(false, password.LockedUntil);
        if (password.LockedUntil is { } lockedUntil && lockedUntil > now)
            return new EvidencePinVerificationResponse(false, lockedUntil);

        var valid = pin is not null
            && PinPattern.IsMatch(pin)
            && IsBcryptHash(password.PasswordHash)
            && _passwordHasher.Verify(pin, password.PasswordHash);
        if (valid)
        {
            password.FailedAttemptCount = 0;
            password.LockedUntil = null;
        }
        else
        {
            password.FailedAttemptCount++;
            if (password.FailedAttemptCount >= MaximumFailedAttempts)
                password.LockedUntil = now.Add(LockDuration);
        }

        password.UpdatedAt = now;
        await _repository.SaveChangesAsync(cancellationToken);
        return new EvidencePinVerificationResponse(valid, password.LockedUntil);
    }

    private async Task ValidateEvidenceAsync(
        Guid userId,
        Guid? sosRequestId,
        string title,
        IReadOnlyList<EvidenceAttachmentRequest>? attachments,
        CancellationToken cancellationToken)
    {
        ValidateUserId(userId);
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 150)
            throw new ArgumentException("Evidence title must contain 1-150 characters.");
        ValidateAttachments(attachments);
        if (sosRequestId is { } sosId && !await _repository.SosRequestOwnedByUserAsync(sosId, userId, cancellationToken))
            throw new ArgumentException("The SOS request does not belong to this user.");
    }

    private static void ValidateAttachments(IReadOnlyList<EvidenceAttachmentRequest>? attachments)
    {
        if (attachments is null || attachments.Count is < 1 or > MaximumAttachmentCount)
            throw new ArgumentException("Evidence must contain between one and five attachments.");
        if (attachments.Count(attachment =>
                string.Equals(attachment.MediaType, "audio", StringComparison.OrdinalIgnoreCase)) > 1)
            throw new ArgumentException("Evidence can contain at most one audio attachment.");
        if (attachments.Select(attachment => attachment.SortOrder).Distinct().Count() != attachments.Count)
            throw new ArgumentException("Attachment sort orders must be unique.");

        foreach (var attachment in attachments)
        {
            var mediaType = attachment.MediaType.Trim().ToLowerInvariant();
            if (mediaType is not ("image" or "audio" or "video"))
                throw new ArgumentException("Unsupported attachment media type.");
            if (string.IsNullOrWhiteSpace(attachment.FileUrl) || attachment.FileUrl.Trim().Length > 2048)
                throw new ArgumentException("Every attachment requires a valid file URL.");
            if (attachment.FileSizeBytes is <= 0 or > MaximumFileSizeBytes)
                throw new ArgumentException("Each attachment must be between 1 byte and 20 MB.");
            if (attachment.SortOrder is < 1 or > MaximumAttachmentCount)
                throw new ArgumentException("Attachment sort order must be between one and five.");
        }
    }

    private static Evidence CreateEntity(
        Guid evidenceId,
        Guid groupId,
        Guid userId,
        Guid? sosRequestId,
        string title,
        string? description,
        IReadOnlyList<EvidenceAttachmentRequest> attachments)
    {
        var createdAt = DateTime.UtcNow;
        return new Evidence
        {
            EvidenceId = evidenceId,
            EvidenceGroupId = groupId,
            OwnerUserId = userId,
            SosRequestId = sosRequestId,
            VersionStatus = "ACTIVE",
            EvidenceTitle = title.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            CreatedAt = createdAt,
            Attachments = attachments
                .OrderBy(attachment => attachment.SortOrder)
                .Select(attachment => new EvidenceAttachment
                {
                    EvidenceAttachmentId = Guid.CreateVersion7(),
                    EvidenceId = evidenceId,
                    MediaType = attachment.MediaType.Trim().ToLowerInvariant(),
                    FileUrl = attachment.FileUrl.Trim(),
                    FileSizeBytes = attachment.FileSizeBytes,
                    CapturedAt = attachment.CapturedAt,
                    SortOrder = attachment.SortOrder,
                    CreatedAt = createdAt
                })
                .ToList()
        };
    }

    private static void ValidateUserId(Guid userId)
    {
        if (userId == Guid.Empty) throw new ArgumentException("A user ID is required.");
    }

    private static void ValidateClientRequestId(Guid clientRequestId)
    {
        if (clientRequestId == Guid.Empty)
            throw new ArgumentException("A client request ID is required.");
    }

    private static void ValidatePin(string pin)
    {
        if (!PinPattern.IsMatch(pin)) throw new ArgumentException("PIN must contain exactly six digits.");
    }

    private static bool IsBcryptHash(string hash) => BcryptHashPattern.IsMatch(hash);

    private static EvidenceAccessStatusResponse ToAccessStatus(EvidencePassword? password)
    {
        var hasPin = password is not null && IsBcryptHash(password.PasswordHash);
        return password.ToAccessStatusResponse(hasPin);
    }
}

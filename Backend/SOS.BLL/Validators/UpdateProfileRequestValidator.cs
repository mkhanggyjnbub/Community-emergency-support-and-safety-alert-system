using System.Text.RegularExpressions;
using SOS.BLL.DTOs.Profile;
using SOS.BLL.Exceptions;

namespace SOS.BLL.Validators;

public sealed class UpdateProfileRequestValidator(ProfileAddressCatalog addresses) : RequestValidator<UpdateProfileRequest>
{
    public const int MaxAvatarBytes = 5 * 1024 * 1024;
    protected override void Validate(UpdateProfileRequest request, List<string> errors)
    {
        if (request.ClearPhoneNumber && !string.IsNullOrWhiteSpace(request.PhoneNumber)) errors.Add("Do not provide a phone number when clearing it.");
        if (request.ClearAddress && !string.IsNullOrWhiteSpace(request.Address)) errors.Add("Do not provide an address when clearing it.");
        if (request.ClearAddress && (!string.IsNullOrWhiteSpace(request.ProvinceCode) || !string.IsNullOrWhiteSpace(request.CommuneCode)))
            errors.Add("Do not provide province or commune codes when clearing the address.");
        if (request.ClearDateOfBirth && request.DateOfBirth is not null) errors.Add("Do not provide a date of birth when clearing it.");
        if (request.FullName?.Trim().Length > 150) errors.Add("Full name must not exceed 150 characters.");
        if (!string.IsNullOrWhiteSpace(request.PhoneNumber) && (request.PhoneNumber.Length > 20 || !Regex.IsMatch(request.PhoneNumber.Trim(), @"^\+?[0-9][0-9 ]{7,18}[0-9]$"))) errors.Add("Phone number is not valid.");
        if (!string.IsNullOrWhiteSpace(request.Gender) && !new[] { "Male", "Female", "Other" }.Contains(request.Gender.Trim(), StringComparer.OrdinalIgnoreCase)) errors.Add("Gender must be Male, Female or Other.");
        if (request.Address?.Length > 1000) errors.Add("Address must not exceed 1000 characters.");
        if (!string.IsNullOrWhiteSpace(request.Address) && addresses.Canonicalize(request.Address) is null)
            errors.Add("Select a valid province/city and a ward/commune belonging to that province.");
        if (!string.IsNullOrWhiteSpace(request.ProvinceCode) || !string.IsNullOrWhiteSpace(request.CommuneCode))
        {
            var selection = addresses.Resolve(request.ProvinceCode, request.CommuneCode);
            if (selection is null) errors.Add("Select valid province and commune codes from the address catalog.");
            else if (!string.IsNullOrWhiteSpace(request.Address) &&
                     !string.Equals(addresses.Canonicalize(request.Address), selection.CanonicalAddress, StringComparison.Ordinal))
                errors.Add("The address does not match the selected province and commune codes.");
        }
        if (request.DateOfBirth > DateOnly.FromDateTime(DateTime.UtcNow)) errors.Add("Date of birth cannot be in the future.");
        if (request.Avatar is not null)
        {
            if (request.AvatarSizeBytes is <= 0 or > MaxAvatarBytes) errors.Add("Avatar must be no larger than 5 MB and cannot be empty.");
            if (!new[] { ".jpg", ".jpeg", ".png" }.Contains(Path.GetExtension(request.AvatarFileName ?? "").ToLowerInvariant())) errors.Add("Avatar must be JPG, JPEG or PNG.");
        }
    }
    public static string ValidateImage(ReadOnlySpan<byte> bytes, string fileName, string? contentType)
    {
        var png = bytes.Length >= 24 && bytes[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) && bytes.Slice(12, 4).SequenceEqual("IHDR"u8);
        var jpeg = bytes.Length >= 4 && bytes[0] == 255 && bytes[1] == 216 && bytes[2] == 255 && bytes[^2] == 255 && bytes[^1] == 217;
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        var mime = png && extension == ".png" ? "image/png" : jpeg && (extension is ".jpg" or ".jpeg") ? "image/jpeg" : null;
        if (mime is null || (!string.IsNullOrEmpty(contentType) && contentType != "application/octet-stream" && contentType != mime && !(mime == "image/jpeg" && contentType == "image/jpg")))
            throw new RequestValidationException("Avatar content does not match a JPG, JPEG or PNG image.");
        return mime;
    }
}

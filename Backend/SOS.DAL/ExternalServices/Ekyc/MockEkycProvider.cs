namespace SOS.DAL.ExternalServices.Ekyc;
// No image analysis. Demo verdicts are never an identity approval.
public sealed class MockEkycProvider : IEkycProvider
{
    public string Mode => "Mock";
    public Task<EkycProviderResult> VerifyAsync(Guid sessionId, EkycImages images, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(new EkycProviderResult(true, EkycVerdicts.StepNames.Select(n => new EkycStepResult(n, "DemoOnly")).ToArray()));
    }
}

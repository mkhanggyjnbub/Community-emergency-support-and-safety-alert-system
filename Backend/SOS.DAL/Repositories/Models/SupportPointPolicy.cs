namespace SOS.DAL.Repositories.Models;

public static class SupportPointPolicy
{
    public const int Minimum = 0;
    public const int Maximum = 100;

    public static SupportPointChange Apply(int currentBalance, int requestedDelta)
    {
        if (currentBalance is < Minimum or > Maximum)
            throw new InvalidOperationException(
                $"Current Support Point balance must be between {Minimum} and {Maximum}.");

        var requestedBalance = (long)currentBalance + requestedDelta;
        var newBalance = (int)Math.Clamp(requestedBalance, Minimum, Maximum);
        return new SupportPointChange(newBalance - currentBalance, newBalance);
    }
}

public readonly record struct SupportPointChange(int AppliedDelta, int NewBalance);

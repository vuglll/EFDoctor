namespace EFDoctor.Cli.Tests;

/// <summary>
/// A test that needs the .NET 11 SDK. It's skipped unless the environment variable
/// <c>EFDoctorTestNet11</c> is <c>true</c>. When it is, a missing SDK fails the test.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class Net11FactAttribute : FactAttribute
{
    public Net11FactAttribute()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("EFDoctorTestNet11"), "true", StringComparison.OrdinalIgnoreCase))
        {
            Skip = "Needs the .NET 11 SDK. Set the environment variable EFDoctorTestNet11 to true to run it.";
        }
    }
}

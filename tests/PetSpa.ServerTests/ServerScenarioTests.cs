// Chạy kịch bản server trên database PostgreSQL thử nghiệm trống do PETSPA_TEST_CONNECTION chỉ định.
// Không đặt biến này thì test được bỏ qua (skipped), để chạy nhanh được unit và architecture test.
[assembly: CaptureConsole]

namespace PetSpa.ServerTests;

public sealed class ServerScenarioTests
{
    internal const string ConnectionVariable = "PETSPA_TEST_CONNECTION";

    [Fact(Timeout = 15 * 60 * 1000)]
    public async Task Api_scenarios_pass_end_to_end_on_PostgreSQL()
    {
        var connection = Environment.GetEnvironmentVariable(ConnectionVariable);
        Assert.SkipWhen(string.IsNullOrWhiteSpace(connection),
            $"Set {ConnectionVariable} to a fresh disposable PostgreSQL database to run the server scenarios.");

        await ServerScenario.RunAsync(connection!);
    }
}

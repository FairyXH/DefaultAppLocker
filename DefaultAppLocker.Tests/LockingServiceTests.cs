using DefaultAppLocker.Core;
using Xunit;

namespace DefaultAppLocker.Tests;

public sealed class LockingServiceTests
{
    [Fact]
    public async Task ContinuousLock_Enable_CreatesMinuteTaskWithMonitorArgument()
    {
        var root = Path.Combine(Path.GetTempPath(), "dal-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var runner = new FakeRunner();
            var service = new LockingService(new ConfigurationStore(root), runner);
            var result = await service.SetContinuousLockAsync(true, 60);
            Assert.True(result.Success);
            var call = Assert.Single(runner.Calls);
            Assert.Equal("schtasks.exe", call.FileName);
            Assert.Contains("/Create /F /TN \"DefaultAppLocker Continuous Lock\"", call.Arguments);
            Assert.Contains("--lock-monitor", call.Arguments);
            Assert.Contains("/SC MINUTE /MO 1", call.Arguments);
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public async Task ContinuousLock_Disable_DeletesTask()
    {
        var root = Path.Combine(Path.GetTempPath(), "dal-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var runner = new FakeRunner();
            var service = new LockingService(new ConfigurationStore(root), runner);
            var result = await service.SetContinuousLockAsync(false, 60);
            Assert.True(result.Success);
            var call = Assert.Single(runner.Calls);
            Assert.Contains("/Delete /F /TN \"DefaultAppLocker Continuous Lock\"", call.Arguments);
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public async Task RestoreAtLogon_EnableAndDisable_UseOnLogonAndDelete()
    {
        var root = Path.Combine(Path.GetTempPath(), "dal-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var runner = new FakeRunner();
            var service = new LockingService(new ConfigurationStore(root), runner);
            Assert.True((await service.SetRestoreAtLogonAsync(true)).Success);
            Assert.Contains("/SC ONLOGON", runner.Calls[0].Arguments);
            Assert.True((await service.SetRestoreAtLogonAsync(false)).Success);
            Assert.Contains("/Delete /F /TN \"DefaultAppLocker Restore At Logon\"", runner.Calls[1].Arguments);
        }
        finally
        {
            TryDelete(root);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
        }
        catch
        {
            // Test cleanup only.
        }
    }

    private sealed class FakeRunner : IProcessRunner
    {
        public List<(string FileName, string Arguments)> Calls { get; } = [];

        public Task<(int ExitCode, string Output, string Error)> RunAsync(string fileName, string arguments, CancellationToken cancellationToken = default)
        {
            Calls.Add((fileName, arguments));
            return Task.FromResult((0, string.Empty, string.Empty));
        }
    }
}

using GymAppManager.Hardware.Abstractions.Contracts;

namespace GymAppManager.Infrastructure.Services;

public sealed class NoOpTurnstileController : ITurnstileController
{
    public Task OpenGateAsync(int gateId, TimeSpan duration, CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }
}

public sealed class SimulatedRfidReader : IRfidReader
{
    public event EventHandler<RfidScan>? CardScanned;

    public Task StartAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public void TriggerScan(string uid, int gateId = 1, string direction = "entry")
    {
        CardScanned?.Invoke(this, new RfidScan(uid, DateTimeOffset.UtcNow, gateId, direction));
    }
}

namespace GymAppManager.Hardware.Abstractions.Contracts;

public sealed record RfidScan(string Uid, DateTimeOffset ScannedAtUtc, int GateId = 1, string Direction = "entry");

public interface IRfidReader
{
    event EventHandler<RfidScan>? CardScanned;
    Task StartAsync(CancellationToken cancellationToken = default);
    Task StopAsync(CancellationToken cancellationToken = default);
}

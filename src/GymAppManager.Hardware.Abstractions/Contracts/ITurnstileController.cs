namespace GymAppManager.Hardware.Abstractions.Contracts;

public interface ITurnstileController
{
    Task OpenGateAsync(int gateId, TimeSpan duration, CancellationToken cancellationToken = default);
}

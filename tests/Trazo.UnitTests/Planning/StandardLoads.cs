using Trazo.Infrastructure.Planning;
using Trazo.Training;

namespace Trazo.UnitTests.Planning;

/// <summary>Somebody with every kilogram up to 20 and every 2.5 from there, on every exercise.</summary>
public sealed class StandardLoads : ILoadAvailabilitySource
{
    public static LoadAvailability Everything { get; } = LoadAvailability.Of(
        Enumerable.Range(1, 19).Select(kg => (decimal)kg).Concat([2.5m, 7.5m, 12.5m, 17.5m])
            .Concat(Enumerable.Range(8, 240).Select(step => step * 2.5m)));

    public Task<LoadBook> ReadAsync(Guid userId, CancellationToken ct) => Task.FromResult(new LoadBook(_ => Everything));
}

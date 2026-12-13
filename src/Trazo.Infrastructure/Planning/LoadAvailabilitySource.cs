using Trazo.Training;

namespace Trazo.Infrastructure.Planning;

/// <summary>Which loads a user can really put on an exercise. The single place a next weight may come from.</summary>
public interface ILoadAvailabilitySource
{
    LoadAvailability For(Guid userId, string exerciseId);
}

/// <summary>TRAZO does not ask anybody for their plates, dumbbells or stacks yet, so nothing is known.</summary>
public sealed class UnknownLoadAvailability : ILoadAvailabilitySource
{
    public LoadAvailability For(Guid userId, string exerciseId) => LoadAvailability.Unknown;
}

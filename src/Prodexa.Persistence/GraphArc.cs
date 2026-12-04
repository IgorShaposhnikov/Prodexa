namespace Prodexa.Persistence;

/// <summary>
/// Identifies a directed AGE edge and its canonical endpoints.
/// </summary>
public sealed record GraphArc(string Id, string FromObjectId, string ToObjectId);

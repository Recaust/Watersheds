namespace Watersheds.Config;

public sealed record WorkUnitDefiningValues(int FlowIterations, int PathingIterations, int ValidationRestarts, int DrainSearchRadius, int StreamTerrainInfluenceRadius, int BufferBetweenStreams, bool MassiveStreamsEnabled);

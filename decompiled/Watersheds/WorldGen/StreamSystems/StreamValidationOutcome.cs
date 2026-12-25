using System.Collections.Generic;
using Watersheds.WorldGen.Coordinates;

namespace Watersheds.WorldGen.StreamSystems;

public sealed class StreamValidationOutcome<TCoordinate> where TCoordinate : struct, IChunkCoordinate
{
	public required StreamSystem<TCoordinate>.ValidToGenerate.OverrideType Status { get; init; }

	public required TCoordinate DrainCoordinate { get; init; }

	public required TCoordinate SourceCoordinate { get; init; }

	public required int Length { get; init; }

	public required double TotalFlow { get; init; }

	public required TCoordinate FirstOverriddenAt { get; init; }

	public required TCoordinate DrainCoordinateOfOverridingChunk { get; init; }

	public required double TotalFlowOfOverridingChunk { get; init; }

	public required ParentStreamConnection ParentConnection { get; init; }

	public required IReadOnlyList<TruncationEvent<TCoordinate>> TruncationsReceived { get; init; }

	public required IReadOnlyList<TruncationEvent<TCoordinate>> TruncationsCaused { get; init; }

	public static StreamValidationOutcome<TCoordinate> Capture(StreamSystem<TCoordinate> stream)
	{
		StreamSystem<TCoordinate>.ValidToGenerate validation = stream.Validation;
		return new StreamValidationOutcome<TCoordinate>
		{
			Status = validation.Status,
			DrainCoordinate = stream.DrainCoordinate,
			SourceCoordinate = stream.TopOfMainStreamCoordinate,
			Length = stream.MainStreamChunkCoordinatesContainer.Count,
			TotalFlow = stream.TotalFlow,
			FirstOverriddenAt = validation.FirstOverriddenAt,
			DrainCoordinateOfOverridingChunk = validation.DrainCoordinateOfOverridingChunk,
			TotalFlowOfOverridingChunk = validation.TotalFlowOfOverridingChunk,
			ParentConnection = stream.ParentConnection,
			TruncationsReceived = stream.TruncationsReceivedHistory,
			TruncationsCaused = stream.TruncationsCausedHistory
		};
	}
}

using System;

namespace Watersheds.WorldGen.StreamSystems.StreamMapping;

public interface IStreamMapLayer : IDisposable
{
	int Width { get; }

	int Height { get; }

	float SamplePoint(int x, int y);

	float SamplePointBilinear(float x, float y);

	void TrimDecompressedChunks();
}

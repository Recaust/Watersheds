using System;

namespace Watersheds.WorldGen.Coordinates;

public interface IMapCoordinate : IEquatable<IMapCoordinate>
{
	int X { get; }

	int Z { get; }
}

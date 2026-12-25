using System;
using System.Linq.Expressions;
using System.Reflection;

namespace Watersheds.WorldGen.Coordinates;

internal static class ChunkCoordinateFactory<TCoordinate> where TCoordinate : struct, IChunkCoordinate
{
	public static readonly Func<int, int, TCoordinate> Create = BuildFactory();

	private static Func<int, int, TCoordinate> BuildFactory()
	{
		ConstructorInfo constructor = typeof(TCoordinate).GetConstructor(new Type[2]
		{
			typeof(int),
			typeof(int)
		}) ?? throw new InvalidOperationException(typeof(TCoordinate).Name + " must declare a public (int, int) constructor for ChunkCoordinateFactory");
		ParameterExpression parameterExpression = Expression.Parameter(typeof(int), "x");
		ParameterExpression parameterExpression2 = Expression.Parameter(typeof(int), "z");
		return Expression.Lambda<Func<int, int, TCoordinate>>(Expression.New(constructor, parameterExpression, parameterExpression2), new ParameterExpression[2] { parameterExpression, parameterExpression2 }).Compile();
	}
}

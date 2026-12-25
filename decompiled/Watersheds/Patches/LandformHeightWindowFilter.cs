using System;

namespace Watersheds.Patches;

internal readonly struct LandformHeightWindowFilter(Array heightWindowsByLandformIndex, Func<object, double> readMinHeight, Func<object, double> readMaxHeight, double sampledHeight)
{
	private readonly Array _heightWindowsByLandformIndex = heightWindowsByLandformIndex;

	private readonly Func<object, double> _readMinHeight = readMinHeight;

	private readonly Func<object, double> _readMaxHeight = readMaxHeight;

	private readonly double _sampledHeight = sampledHeight;

	public bool Excludes(int landformIndex)
	{
		if (_heightWindowsByLandformIndex == null || landformIndex >= _heightWindowsByLandformIndex.Length)
		{
			return false;
		}
		object value = _heightWindowsByLandformIndex.GetValue(landformIndex);
		if (value == null)
		{
			return false;
		}
		if (!(_sampledHeight < _readMinHeight(value)))
		{
			return _sampledHeight > _readMaxHeight(value);
		}
		return true;
	}
}

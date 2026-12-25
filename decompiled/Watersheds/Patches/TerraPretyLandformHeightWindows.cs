using System;
using System.Reflection;
using HarmonyLib;

namespace Watersheds.Patches;

internal sealed class TerraPretyLandformHeightWindows
{
	private readonly FieldInfo _landformsHeightsField;

	private readonly FieldInfo _heightWindowsByIndexField;

	private readonly Func<object, double> _readMinHeight;

	private readonly Func<object, double> _readMaxHeight;

	private TerraPretyLandformHeightWindows(FieldInfo landformsHeightsField, FieldInfo heightWindowsByIndexField, Func<object, double> readMinHeight, Func<object, double> readMaxHeight)
	{
		_landformsHeightsField = landformsHeightsField;
		_heightWindowsByIndexField = heightWindowsByIndexField;
		_readMinHeight = readMinHeight;
		_readMaxHeight = readMaxHeight;
	}

	public static TerraPretyLandformHeightWindows TryBuild(Type landformHeightNoiseType)
	{
		FieldInfo fieldInfo = AccessTools.Field(landformHeightNoiseType, "landformsHeights");
		if (fieldInfo == null)
		{
			return null;
		}
		FieldInfo fieldInfo2 = AccessTools.Field(fieldInfo.FieldType, "LandformHeightsByIndex");
		if (fieldInfo2 == null)
		{
			return null;
		}
		Type elementType = fieldInfo2.FieldType.GetElementType();
		if (elementType == null)
		{
			return null;
		}
		Func<object, double> func = CompiledReflection.ObjectFieldGetter<double>(elementType, "minHeight");
		Func<object, double> func2 = CompiledReflection.ObjectFieldGetter<double>(elementType, "maxHeight");
		if (func == null || func2 == null)
		{
			return null;
		}
		return new TerraPretyLandformHeightWindows(fieldInfo, fieldInfo2, func, func2);
	}

	public LandformHeightWindowFilter FilterForHeight(double sampledHeight)
	{
		object value = _landformsHeightsField.GetValue(null);
		Array heightWindowsByLandformIndex = ((value == null) ? null : (_heightWindowsByIndexField.GetValue(value) as Array));
		return new LandformHeightWindowFilter(heightWindowsByLandformIndex, _readMinHeight, _readMaxHeight, sampledHeight);
	}
}

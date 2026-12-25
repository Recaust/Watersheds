using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using Vintagestory.API.Common;
using Watersheds.Config;

namespace Watersheds.Commands;

public class ConfigOverrideCommands
{
	private static readonly string[] CategoryNames = new string[15]
	{
		"TerrainAnalysis", "FlowSimulation", "StreamGeneration", "StreamPathing", "StreamNoiseAndCarving", "Meandering", "Braided", "StreamDimensions", "StreambedFeatures", "StreamWater",
		"StreambankVegetation", "StreambedDecoration", "StreamSound", "RiversCompatibility", "RidgeGullyErosionFilter"
	};

	private static readonly HashSet<string> ProtectedConfigs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "FlowSimulation.FlowStageIterationsPerChunk", "FlowSimulation.PressureTowardsDrainRadiusInChunks", "StreamGeneration.MaxStreamLength", "StreamGeneration.StreamTerrainInfluenceRadius", "StreamPathing.StreamConflictChainDepth" };

	private static readonly HashSet<Type> SupportedTypes = new HashSet<Type>
	{
		typeof(int),
		typeof(float),
		typeof(double),
		typeof(bool),
		typeof(float[])
	};

	public TextCommandResult CmdTestConfigChange(TextCommandCallingArgs args)
	{
		if (args.Parsers[0].IsMissing)
		{
			return ShowUsage();
		}
		string text = ((string)args[0]).Trim();
		string[] array = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		string text2 = array[0];
		WatershedsConfigAccess instanceOrNull = WatershedsConfigAccess.InstanceOrNull;
		if (instanceOrNull == null)
		{
			return TextCommandResult.Error("Config not initialised yet.");
		}
		PropertyInfo propertyInfo = FindCategoryProperty(text2);
		if (propertyInfo == null)
		{
			return TextCommandResult.Error("Unknown category '" + text2 + "'. Valid categories: " + string.Join(", ", CategoryNames));
		}
		object value = propertyInfo.GetValue(instanceOrNull);
		if (value == null)
		{
			return TextCommandResult.Error("Category '" + text2 + "' has no config object.");
		}
		if (array.Length < 2)
		{
			return ListProperties(propertyInfo.Name, value);
		}
		string text3 = array[1];
		if (!TryNavigatePropertyPath(value, text3, out var targetObj, out var targetProp, out var errorMessage))
		{
			return TextCommandResult.Error($"Unknown property '{text3}' in {propertyInfo.Name}. {errorMessage}");
		}
		if (targetProp.GetSetMethod() == null)
		{
			return TextCommandResult.Error("Property '" + text3 + "' is read-only.");
		}
		if (!SupportedTypes.Contains(targetProp.PropertyType))
		{
			return TextCommandResult.Error($"Property '{text3}' has unsupported type '{targetProp.PropertyType.Name}'.");
		}
		object value2 = targetProp.GetValue(targetObj);
		if (array.Length < 3)
		{
			string typeLabel = GetTypeLabel(targetProp.PropertyType);
			string value3 = FormatValue(value2);
			return TextCommandResult.Success($"{text3} is currently {value3} ({typeLabel})");
		}
		string item = propertyInfo.Name + "." + text3;
		if (ProtectedConfigs.Contains(item))
		{
			return TextCommandResult.Error("'" + text3 + "' can't be changed at runtime for a world that's already been created without corrupting the watershed model. Change it in the config file and start a new world instead.");
		}
		string text4 = string.Join(" ", array.Skip(2));
		if (!TryParseValue(text4, targetProp.PropertyType, out var result, out var errorHint))
		{
			return TextCommandResult.Error($"Cannot parse '{text4}' as {GetTypeLabel(targetProp.PropertyType)}. Expected: {errorHint}");
		}
		targetProp.SetValue(targetObj, result);
		string value4 = FormatValue(value2);
		string value5 = FormatValue(result);
		return TextCommandResult.Success($"{text3} is set to {value5}, Previous: {value4}. " + "This setting will reset to the config file values on next restart. Regenerate some chunks with \"/wgen regen\" to see your changes.");
	}

	private static TextCommandResult ShowUsage()
	{
		return TextCommandResult.Success("Usage: testconfigchange [Category] [PropertyPath] [Value]\nCategories: " + string.Join(", ", CategoryNames));
	}

	private static PropertyInfo FindCategoryProperty(string categoryName)
	{
		Type typeFromHandle = typeof(WatershedsConfigAccess);
		return typeFromHandle.GetProperties(BindingFlags.Instance | BindingFlags.Public).FirstOrDefault((PropertyInfo p) => p.Name.Equals(categoryName, StringComparison.OrdinalIgnoreCase));
	}

	private static bool TryNavigatePropertyPath(object rootObj, string path, out object targetObj, out PropertyInfo targetProp, out string errorMessage)
	{
		string[] array = path.Split('.');
		object obj = rootObj;
		Type type = rootObj.GetType();
		for (int i = 0; i < array.Length; i++)
		{
			PropertyInfo property = type.GetProperty(array[i], BindingFlags.IgnoreCase | BindingFlags.Instance | BindingFlags.Public);
			if (property == null)
			{
				List<string> settablePropertyNames = GetSettablePropertyNames(type, "");
				errorMessage = "Valid properties: " + string.Join(", ", settablePropertyNames);
				targetObj = null;
				targetProp = null;
				return false;
			}
			if (i < array.Length - 1)
			{
				obj = property.GetValue(obj);
				if (obj == null)
				{
					errorMessage = "Intermediate property '" + array[i] + "' is null.";
					targetObj = null;
					targetProp = null;
					return false;
				}
				type = obj.GetType();
				continue;
			}
			targetObj = obj;
			targetProp = property;
			errorMessage = null;
			return true;
		}
		targetObj = null;
		targetProp = null;
		errorMessage = "Empty property path.";
		return false;
	}

	private static TextCommandResult ListProperties(string categoryName, object categoryObj)
	{
		List<string> settablePropertyNames = GetSettablePropertyNames(categoryObj.GetType(), "");
		if (settablePropertyNames.Count == 0)
		{
			return TextCommandResult.Success(categoryName + " has no settable properties.");
		}
		List<string> list = new List<string>();
		CollectPropertyEntries(categoryObj, categoryObj.GetType(), "", list);
		StringBuilder stringBuilder = new StringBuilder();
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(25, 1, stringBuilder2);
		handler.AppendLiteral("Settable properties for ");
		handler.AppendFormatted(categoryName);
		handler.AppendLiteral(":");
		stringBuilder3.AppendLine(ref handler);
		foreach (string item in list)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder4 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(2, 1, stringBuilder2);
			handler.AppendLiteral("  ");
			handler.AppendFormatted(item);
			stringBuilder4.AppendLine(ref handler);
		}
		return TextCommandResult.Success(stringBuilder.ToString().TrimEnd());
	}

	private static List<string> GetSettablePropertyNames(Type type, string prefix)
	{
		List<string> list = new List<string>();
		PropertyInfo[] properties = type.GetProperties(BindingFlags.Instance | BindingFlags.Public);
		foreach (PropertyInfo propertyInfo in properties)
		{
			if (!(propertyInfo.GetSetMethod() == null))
			{
				string text = (string.IsNullOrEmpty(prefix) ? propertyInfo.Name : (prefix + "." + propertyInfo.Name));
				if (SupportedTypes.Contains(propertyInfo.PropertyType))
				{
					list.Add(text);
				}
				else if (propertyInfo.PropertyType != typeof(string) && propertyInfo.PropertyType.IsClass)
				{
					list.AddRange(GetSettablePropertyNames(propertyInfo.PropertyType, text));
				}
			}
		}
		return list;
	}

	private static void CollectPropertyEntries(object obj, Type type, string prefix, List<string> entries)
	{
		PropertyInfo[] properties = type.GetProperties(BindingFlags.Instance | BindingFlags.Public);
		foreach (PropertyInfo propertyInfo in properties)
		{
			if (propertyInfo.GetSetMethod() == null)
			{
				continue;
			}
			string text = (string.IsNullOrEmpty(prefix) ? propertyInfo.Name : (prefix + "." + propertyInfo.Name));
			if (SupportedTypes.Contains(propertyInfo.PropertyType))
			{
				string typeLabel = GetTypeLabel(propertyInfo.PropertyType);
				entries.Add(text + " (" + typeLabel + ")");
			}
			else if (propertyInfo.PropertyType != typeof(string) && propertyInfo.PropertyType.IsClass)
			{
				object value = propertyInfo.GetValue(obj);
				if (value != null)
				{
					CollectPropertyEntries(value, propertyInfo.PropertyType, text, entries);
				}
			}
		}
	}

	private static bool TryParseValue(string input, Type targetType, out object result, out string errorHint)
	{
		result = null;
		errorHint = null;
		if (targetType == typeof(int))
		{
			if (int.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result2))
			{
				result = result2;
				return true;
			}
			errorHint = "an integer number (e.g. 12)";
			return false;
		}
		if (targetType == typeof(float))
		{
			if (float.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out var result3))
			{
				result = result3;
				return true;
			}
			errorHint = "a decimal number (e.g. 1.5)";
			return false;
		}
		if (targetType == typeof(double))
		{
			if (double.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out var result4))
			{
				result = result4;
				return true;
			}
			errorHint = "a decimal number (e.g. 1.5)";
			return false;
		}
		if (targetType == typeof(bool))
		{
			if (bool.TryParse(input, out var result5))
			{
				result = result5;
				return true;
			}
			errorHint = "true or false";
			return false;
		}
		if (targetType == typeof(float[]))
		{
			string[] array = input.Split(',', StringSplitOptions.TrimEntries);
			float[] array2 = new float[array.Length];
			for (int i = 0; i < array.Length; i++)
			{
				if (!float.TryParse(array[i], NumberStyles.Float, CultureInfo.InvariantCulture, out array2[i]))
				{
					errorHint = "comma-separated decimal numbers (e.g. 1.0,2.5,3.0)";
					return false;
				}
			}
			result = array2;
			return true;
		}
		errorHint = "unsupported type " + targetType.Name;
		return false;
	}

	private static string GetTypeLabel(Type type)
	{
		if (type == typeof(int))
		{
			return "int";
		}
		if (type == typeof(float))
		{
			return "float";
		}
		if (type == typeof(double))
		{
			return "double";
		}
		if (type == typeof(bool))
		{
			return "bool";
		}
		if (type == typeof(float[]))
		{
			return "float[]";
		}
		return type.Name;
	}

	private static string FormatValue(object value)
	{
		if (value is float[] source)
		{
			return string.Join(",", source.Select((float f) => f.ToString(CultureInfo.InvariantCulture)));
		}
		if (value is float num)
		{
			return num.ToString(CultureInfo.InvariantCulture);
		}
		if (!(value is double num2))
		{
			return value?.ToString() ?? "null";
		}
		return num2.ToString(CultureInfo.InvariantCulture);
	}
}

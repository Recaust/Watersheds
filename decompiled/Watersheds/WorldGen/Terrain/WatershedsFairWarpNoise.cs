using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using Vintagestory.API.MathTools;

namespace Watersheds.WorldGen.Terrain;

public sealed class WatershedsFairWarpNoise
{
	private readonly struct OctavePermTables(byte[] permX, byte[] permX2D, byte[] permZ, byte[] permZ2D)
	{
		public readonly byte[] PermX = permX;

		public readonly byte[] PermX2D = permX2D;

		public readonly byte[] PermZ = permZ;

		public readonly byte[] PermZ2D = permZ2D;
	}

	private sealed class CacheEntry
	{
		public SimplexNoise WarpX;

		public SimplexNoise WarpZ;

		public WatershedsFairWarpNoise Sampler;
	}

	private const double STRETCH_2D = -0.211324865405187;

	private const double SQUISH_2D = 0.366025403784439;

	private const double NORM_2D_WARP = 0.020435461373899677;

	private const int HashCount = 64;

	private const int ContributionsPerChain = 4;

	private const double UnusedContributionOffset = 10000000000.0;

	private static readonly double[] s_contribOffsets;

	private static readonly int[] s_contribCellOffsets;

	private static readonly double[] s_warpVectors;

	private static readonly string s_staticInitFailure;

	private readonly double[] frequencies;

	private readonly double[] amplitudes;

	private readonly OctavePermTables[] octavePermTables;

	private static volatile CacheEntry cache;

	static WatershedsFairWarpNoise()
	{
		try
		{
			FieldInfo fieldInfo = typeof(SimplexNoiseOctave).GetField("lookup2D", BindingFlags.Static | BindingFlags.NonPublic) ?? throw new MissingFieldException("SimplexNoiseOctave", "lookup2D");
			FieldInfo fieldInfo2 = typeof(SimplexNoiseOctave).GetField("warpUpgradeVectors2D", BindingFlags.Static | BindingFlags.NonPublic) ?? throw new MissingFieldException("SimplexNoiseOctave", "warpUpgradeVectors2D");
			Array array = (Array)fieldInfo.GetValue(null);
			double[] array2 = (double[])fieldInfo2.GetValue(null);
			if (array == null || array.Length != 64)
			{
				throw new InvalidOperationException("lookup2D missing or unexpected length.");
			}
			if (array2 == null || array2.Length < 384)
			{
				throw new InvalidOperationException("warpUpgradeVectors2D missing or unexpectedly short.");
			}
			Type elementType = array.GetType().GetElementType();
			FieldInfo field = elementType.GetField("dx", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			FieldInfo field2 = elementType.GetField("dy", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			FieldInfo field3 = elementType.GetField("xsb", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			FieldInfo field4 = elementType.GetField("ysb", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			FieldInfo field5 = elementType.GetField("Next", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (field == null || field2 == null || field3 == null || field4 == null || field5 == null)
			{
				throw new MissingFieldException(elementType.Name, "dx/dy/xsb/ysb/Next");
			}
			double[] array3 = new double[512];
			int[] array4 = new int[512];
			for (int i = 0; i < 64; i++)
			{
				object value = array.GetValue(i);
				for (int j = 0; j < 4; j++)
				{
					int num = (i * 4 + j) * 2;
					if (value != null)
					{
						array3[num] = (double)field.GetValue(value);
						array3[num + 1] = (double)field2.GetValue(value);
						array4[num] = (int)field3.GetValue(value);
						array4[num + 1] = (int)field4.GetValue(value);
						value = field5.GetValue(value);
					}
					else
					{
						array3[num] = 10000000000.0;
						array3[num + 1] = 10000000000.0;
					}
				}
				if (value != null)
				{
					throw new InvalidOperationException($"lookup2D chain for hash {i} has more than {4} contributions.");
				}
			}
			s_contribOffsets = array3;
			s_contribCellOffsets = array4;
			s_warpVectors = array2;
		}
		catch (Exception ex)
		{
			s_staticInitFailure = ex.Message;
		}
	}

	private WatershedsFairWarpNoise(double[] frequencies, double[] amplitudes, OctavePermTables[] octavePermTables)
	{
		this.frequencies = frequencies;
		this.amplitudes = amplitudes;
		this.octavePermTables = octavePermTables;
	}

	public static WatershedsFairWarpNoise GetOrCreate(SimplexNoise distort2dx, SimplexNoise distort2dz)
	{
		CacheEntry cacheEntry = cache;
		if (cacheEntry == null || cacheEntry.WarpX != distort2dx || cacheEntry.WarpZ != distort2dz)
		{
			cacheEntry = (cache = new CacheEntry
			{
				WarpX = distort2dx,
				WarpZ = distort2dz,
				Sampler = TryCreate(distort2dx, distort2dz)
			});
		}
		return cacheEntry.Sampler;
	}

	public static void ClearCache()
	{
		cache = null;
	}

	private static WatershedsFairWarpNoise TryCreate(SimplexNoise distort2dx, SimplexNoise distort2dz)
	{
		if (s_staticInitFailure != null)
		{
			return null;
		}
		try
		{
			double[] array = distort2dx.frequencies;
			double[] array2 = distort2dx.amplitudes;
			SimplexNoiseOctave[] octaves = distort2dx.octaves;
			SimplexNoiseOctave[] octaves2 = distort2dz.octaves;
			if (array == null || array2 == null || octaves == null || octaves2 == null || array.Length < array2.Length || octaves.Length < array2.Length || octaves2.Length < array2.Length)
			{
				return null;
			}
			FieldInfo field = typeof(SimplexNoiseOctave).GetField("perm", BindingFlags.Instance | BindingFlags.NonPublic);
			FieldInfo field2 = typeof(SimplexNoiseOctave).GetField("perm2D", BindingFlags.Instance | BindingFlags.NonPublic);
			if (field == null || field2 == null)
			{
				return null;
			}
			OctavePermTables[] array3 = new OctavePermTables[array2.Length];
			for (int i = 0; i < array2.Length; i++)
			{
				byte[] array4 = (byte[])field.GetValue(octaves[i]);
				byte[] array5 = (byte[])field2.GetValue(octaves[i]);
				byte[] array6 = (byte[])field.GetValue(octaves2[i]);
				byte[] array7 = (byte[])field2.GetValue(octaves2[i]);
				if (array4 == null || array4.Length != 256 || array5 == null || array5.Length != 256 || array6 == null || array6.Length != 256 || array7 == null || array7.Length != 256)
				{
					return null;
				}
				array3[i] = new OctavePermTables(array4, array5, array6, array7);
			}
			return new WatershedsFairWarpNoise(array, array2, array3);
		}
		catch (Exception)
		{
			return null;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveOptimization)]
	public void WarpVector(double x, double y, out double distX, out double distY)
	{
		double num = 0.0;
		double num2 = 0.0;
		double[] array = frequencies;
		double[] array2 = amplitudes;
		OctavePermTables[] array3 = octavePermTables;
		for (int i = 0; i < array2.Length; i++)
		{
			double num3 = array[i];
			EvaluateOctave(in array3[i], x * num3, y * num3, out var distX2, out var distY2);
			num += distX2 * array2[i];
			num2 += distY2 * array2[i];
		}
		distX = num;
		distY = num2;
	}

	[MethodImpl(MethodImplOptions.AggressiveOptimization)]
	private static void EvaluateOctave(in OctavePermTables tables, double x, double y, out double distX, out double distY)
	{
		double num = (x + y) * -0.211324865405187;
		double num2 = x + num;
		double num3 = y + num;
		int num4 = (int)Math.Floor(num2);
		int num5 = (int)Math.Floor(num3);
		num2 -= (double)num4;
		num3 -= (double)num5;
		double num6 = (double)(num4 + num5) * 0.366025403784439;
		double num7 = x - ((double)num4 + num6);
		double num8 = y - ((double)num5 + num6);
		double num9 = num2 + num3;
		uint num10 = (uint)(num2 - num3 + 1.0) | ((uint)num9 << 1) | ((uint)(num9 + num3) << 2) | ((uint)(num9 + num2) << 4);
		ref double arrayDataReference = ref MemoryMarshal.GetArrayDataReference(s_contribOffsets);
		ref int arrayDataReference2 = ref MemoryMarshal.GetArrayDataReference(s_contribCellOffsets);
		ref double arrayDataReference3 = ref MemoryMarshal.GetArrayDataReference(s_warpVectors);
		ref byte arrayDataReference4 = ref MemoryMarshal.GetArrayDataReference(tables.PermX);
		ref byte arrayDataReference5 = ref MemoryMarshal.GetArrayDataReference(tables.PermX2D);
		ref byte arrayDataReference6 = ref MemoryMarshal.GetArrayDataReference(tables.PermZ);
		ref byte arrayDataReference7 = ref MemoryMarshal.GetArrayDataReference(tables.PermZ2D);
		int num11 = (int)(num10 * 8);
		double num12 = 0.0;
		double num13 = 0.0;
		for (int i = 0; i < 4; i++)
		{
			double num14 = num7 + Unsafe.Add(ref arrayDataReference, num11);
			double num15 = num8 + Unsafe.Add(ref arrayDataReference, num11 + 1);
			double num16 = 2.0 - num14 * num14 - num15 * num15;
			if (num16 > 0.0)
			{
				int num17 = num4 + Unsafe.Add(ref arrayDataReference2, num11);
				int num18 = num5 + Unsafe.Add(ref arrayDataReference2, num11 + 1);
				int num19 = Unsafe.Add(ref arrayDataReference5, (Unsafe.Add(ref arrayDataReference4, num17 & 0xFF) + num18) & 0xFF);
				int num20 = Unsafe.Add(ref arrayDataReference7, (Unsafe.Add(ref arrayDataReference6, num17 & 0xFF) + num18) & 0xFF);
				int num21 = (num19 * 8 + num20) * 3;
				double num22 = Unsafe.Add(ref arrayDataReference3, num21);
				double num23 = Unsafe.Add(ref arrayDataReference3, num21 + 1);
				double num24 = Unsafe.Add(ref arrayDataReference3, num21 + 2) * num14 + Unsafe.Add(ref arrayDataReference3, num21 + 3) * num15;
				double num25 = Unsafe.Add(ref arrayDataReference3, num21 + 4) * num14 + Unsafe.Add(ref arrayDataReference3, num21 + 5) * num15;
				num16 *= num16;
				num16 *= num16;
				num12 += num16 * (num24 * num22 + num25 * num23);
				num13 += num16 * (num24 * num23 - num25 * num22);
			}
			num11 += 2;
		}
		distX = num12 * 0.020435461373899677;
		distY = num13 * 0.020435461373899677;
	}

	[MethodImpl(MethodImplOptions.AggressiveOptimization)]
	public void WarpVectorBatch(ReadOnlySpan<double> xs, ReadOnlySpan<double> ys, Span<double> outX, Span<double> outY)
	{
		int i = 0;
		if (Avx.IsSupported)
		{
			for (; i + 4 <= xs.Length; i += 4)
			{
				WarpVector4(xs.Slice(i, 4), ys.Slice(i, 4), outX.Slice(i, 4), outY.Slice(i, 4));
			}
		}
		for (; i < xs.Length; i++)
		{
			WarpVector(xs[i], ys[i], out outX[i], out outY[i]);
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveOptimization)]
	private void WarpVector4(ReadOnlySpan<double> xs, ReadOnlySpan<double> ys, Span<double> outX, Span<double> outY)
	{
		Vector256<double> vector = Vector256.Create(xs[0], xs[1], xs[2], xs[3]);
		Vector256<double> vector2 = Vector256.Create(ys[0], ys[1], ys[2], ys[3]);
		Vector256<double> zero = Vector256<double>.Zero;
		Vector256<double> zero2 = Vector256<double>.Zero;
		double[] array = frequencies;
		double[] array2 = amplitudes;
		OctavePermTables[] array3 = octavePermTables;
		for (int i = 0; i < array2.Length; i++)
		{
			Vector256<double> vector3 = Vector256.Create(array[i]);
			Vector256<double> vector4 = Vector256.Create(array2[i]);
			EvaluateOctave4(in array3[i], vector * vector3, vector2 * vector3, out var distX, out var distY);
			zero += distX * vector4;
			zero2 += distY * vector4;
		}
		outX[0] = zero.GetElement(0);
		outX[1] = zero.GetElement(1);
		outX[2] = zero.GetElement(2);
		outX[3] = zero.GetElement(3);
		outY[0] = zero2.GetElement(0);
		outY[1] = zero2.GetElement(1);
		outY[2] = zero2.GetElement(2);
		outY[3] = zero2.GetElement(3);
	}

	[MethodImpl(MethodImplOptions.AggressiveOptimization)]
	private static void EvaluateOctave4(in OctavePermTables tables, Vector256<double> x, Vector256<double> y, out Vector256<double> distX, out Vector256<double> distY)
	{
		Vector256<double> vector = (x + y) * Vector256.Create(-0.211324865405187);
		Vector256<double> vector2 = x + vector;
		Vector256<double> vector3 = y + vector;
		Vector256<double> vector4 = Avx.Floor(vector2);
		Vector256<double> vector5 = Avx.Floor(vector3);
		Vector128<int> vector6 = Avx.ConvertToVector128Int32WithTruncation(vector4);
		Vector128<int> vector7 = Avx.ConvertToVector128Int32WithTruncation(vector5);
		vector2 -= vector4;
		vector3 -= vector5;
		Vector256<double> vector8 = Avx.ConvertToVector256Double(Sse2.Add(vector6, vector7)) * Vector256.Create(0.366025403784439);
		Vector256<double> vector9 = x - (Avx.ConvertToVector256Double(vector6) + vector8);
		Vector256<double> vector10 = y - (Avx.ConvertToVector256Double(vector7) + vector8);
		Vector256<double> vector11 = vector2 + vector3;
		Vector128<int> value = Sse2.Or(Sse2.Or(Avx.ConvertToVector128Int32WithTruncation(vector2 - vector3 + Vector256.Create(1.0)), Sse2.ShiftLeftLogical(Avx.ConvertToVector128Int32WithTruncation(vector11), 1)), Sse2.Or(Sse2.ShiftLeftLogical(Avx.ConvertToVector128Int32WithTruncation(vector11 + vector3), 2), Sse2.ShiftLeftLogical(Avx.ConvertToVector128Int32WithTruncation(vector11 + vector2), 4)));
		Vector128<int> vector12 = Sse2.ShiftLeftLogical(value, 3);
		int element = vector12.GetElement(0);
		int element2 = vector12.GetElement(1);
		int element3 = vector12.GetElement(2);
		int element4 = vector12.GetElement(3);
		int element5 = vector6.GetElement(0);
		int element6 = vector6.GetElement(1);
		int element7 = vector6.GetElement(2);
		int element8 = vector6.GetElement(3);
		int element9 = vector7.GetElement(0);
		int element10 = vector7.GetElement(1);
		int element11 = vector7.GetElement(2);
		int element12 = vector7.GetElement(3);
		ref double arrayDataReference = ref MemoryMarshal.GetArrayDataReference(s_contribOffsets);
		ref int arrayDataReference2 = ref MemoryMarshal.GetArrayDataReference(s_contribCellOffsets);
		ref double arrayDataReference3 = ref MemoryMarshal.GetArrayDataReference(s_warpVectors);
		ref byte arrayDataReference4 = ref MemoryMarshal.GetArrayDataReference(tables.PermX);
		ref byte arrayDataReference5 = ref MemoryMarshal.GetArrayDataReference(tables.PermX2D);
		ref byte arrayDataReference6 = ref MemoryMarshal.GetArrayDataReference(tables.PermZ);
		ref byte arrayDataReference7 = ref MemoryMarshal.GetArrayDataReference(tables.PermZ2D);
		Vector256<double> zero = Vector256<double>.Zero;
		Vector256<double> zero2 = Vector256<double>.Zero;
		Vector256<double> vector13 = Vector256.Create(2.0);
		for (int i = 0; i < 8; i += 2)
		{
			Vector256<double> vector14 = Vector256.Create(Unsafe.Add(ref arrayDataReference, element + i), Unsafe.Add(ref arrayDataReference, element2 + i), Unsafe.Add(ref arrayDataReference, element3 + i), Unsafe.Add(ref arrayDataReference, element4 + i));
			Vector256<double> vector15 = Vector256.Create(Unsafe.Add(ref arrayDataReference, element + i + 1), Unsafe.Add(ref arrayDataReference, element2 + i + 1), Unsafe.Add(ref arrayDataReference, element3 + i + 1), Unsafe.Add(ref arrayDataReference, element4 + i + 1));
			Vector256<double> vector16 = vector9 + vector14;
			Vector256<double> vector17 = vector10 + vector15;
			Vector256<double> vector18 = Avx.Max(vector13 - vector16 * vector16 - vector17 * vector17, Vector256<double>.Zero);
			int num = WarpGradientIndex(ref arrayDataReference4, ref arrayDataReference5, ref arrayDataReference6, ref arrayDataReference7, element5 + Unsafe.Add(ref arrayDataReference2, element + i), element9 + Unsafe.Add(ref arrayDataReference2, element + i + 1));
			int num2 = WarpGradientIndex(ref arrayDataReference4, ref arrayDataReference5, ref arrayDataReference6, ref arrayDataReference7, element6 + Unsafe.Add(ref arrayDataReference2, element2 + i), element10 + Unsafe.Add(ref arrayDataReference2, element2 + i + 1));
			int num3 = WarpGradientIndex(ref arrayDataReference4, ref arrayDataReference5, ref arrayDataReference6, ref arrayDataReference7, element7 + Unsafe.Add(ref arrayDataReference2, element3 + i), element11 + Unsafe.Add(ref arrayDataReference2, element3 + i + 1));
			int num4 = WarpGradientIndex(ref arrayDataReference4, ref arrayDataReference5, ref arrayDataReference6, ref arrayDataReference7, element8 + Unsafe.Add(ref arrayDataReference2, element4 + i), element12 + Unsafe.Add(ref arrayDataReference2, element4 + i + 1));
			Vector256<double> vector19 = Vector256.Create(Unsafe.Add(ref arrayDataReference3, num), Unsafe.Add(ref arrayDataReference3, num2), Unsafe.Add(ref arrayDataReference3, num3), Unsafe.Add(ref arrayDataReference3, num4));
			Vector256<double> vector20 = Vector256.Create(Unsafe.Add(ref arrayDataReference3, num + 1), Unsafe.Add(ref arrayDataReference3, num2 + 1), Unsafe.Add(ref arrayDataReference3, num3 + 1), Unsafe.Add(ref arrayDataReference3, num4 + 1));
			Vector256<double> vector21 = Vector256.Create(Unsafe.Add(ref arrayDataReference3, num + 2), Unsafe.Add(ref arrayDataReference3, num2 + 2), Unsafe.Add(ref arrayDataReference3, num3 + 2), Unsafe.Add(ref arrayDataReference3, num4 + 2));
			Vector256<double> vector22 = Vector256.Create(Unsafe.Add(ref arrayDataReference3, num + 3), Unsafe.Add(ref arrayDataReference3, num2 + 3), Unsafe.Add(ref arrayDataReference3, num3 + 3), Unsafe.Add(ref arrayDataReference3, num4 + 3));
			Vector256<double> vector23 = Vector256.Create(Unsafe.Add(ref arrayDataReference3, num + 4), Unsafe.Add(ref arrayDataReference3, num2 + 4), Unsafe.Add(ref arrayDataReference3, num3 + 4), Unsafe.Add(ref arrayDataReference3, num4 + 4));
			Vector256<double> vector24 = Vector256.Create(Unsafe.Add(ref arrayDataReference3, num + 5), Unsafe.Add(ref arrayDataReference3, num2 + 5), Unsafe.Add(ref arrayDataReference3, num3 + 5), Unsafe.Add(ref arrayDataReference3, num4 + 5));
			Vector256<double> vector25 = vector21 * vector16 + vector22 * vector17;
			Vector256<double> vector26 = vector23 * vector16 + vector24 * vector17;
			vector18 *= vector18;
			vector18 *= vector18;
			zero += vector18 * (vector25 * vector19 + vector26 * vector20);
			zero2 += vector18 * (vector25 * vector20 - vector26 * vector19);
		}
		Vector256<double> vector27 = Vector256.Create(0.020435461373899677);
		distX = zero * vector27;
		distY = zero2 * vector27;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static int WarpGradientIndex(ref byte permX, ref byte permX2D, ref byte permZ, ref byte permZ2D, int px, int py)
	{
		int elementOffset = px & 0xFF;
		int num = Unsafe.Add(ref permX2D, (Unsafe.Add(ref permX, elementOffset) + py) & 0xFF);
		int num2 = Unsafe.Add(ref permZ2D, (Unsafe.Add(ref permZ, elementOffset) + py) & 0xFF);
		return (num * 8 + num2) * 3;
	}
}

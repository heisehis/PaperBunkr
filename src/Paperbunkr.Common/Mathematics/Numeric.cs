using System;
using System.Drawing;
using System.Linq;

namespace cYo.Common.Mathematics
{
	public static class Numeric
	{
		public static float PI = (float)Math.PI;

		public static float FloatEpsilon = float.MinValue;

		public static double DoubleEpsilon = double.MinValue;

		public static float Log(double a)
		{
			return (float)Math.Log(a);
		}

		public static float Log(double a, double newBase)
		{
			return (float)Math.Log(a, newBase);
		}

		public static float Sin(float angle)
		{
			return (float)Math.Sin(angle);
		}

		public static int Clamp(this int value, int min, int max)
		{
			return Math.Max(Math.Min(value, max), min);
		}

		public static float Clamp(this float value, float min, float max)
		{
			return Math.Max(Math.Min(value, max), min);
		}

		public static double Clamp(this double value, double min, double max)
		{
			return Math.Max(Math.Min(value, max), min);
		}

		public static bool CompareTo(this float f, float t, float limit)
		{
			return Math.Abs(f - t) < limit;
		}

		public static bool CompareTo(this int f, int t, int limit)
		{
			return Math.Abs(f - t) < limit;
		}

		public static bool CompareTo(this Size f, Size t, int limit)
		{
			if (f.Width.CompareTo(t.Width, limit))
			{
				return f.Height.CompareTo(t.Height, limit);
			}
			return false;
		}

		public static bool Equals(float a, float b)
		{
			if (a > b - FloatEpsilon)
			{
				return a < b + FloatEpsilon;
			}
			return false;
		}

		public static bool Equals(double a, double b)
		{
			if (a > b - DoubleEpsilon)
			{
				return a < b + DoubleEpsilon;
			}
			return false;
		}

		public static int Select(int n, int[] values, bool wrap)
		{
			int num = values.Length;
			if (n > values[num - 1])
			{
				if (wrap)
				{
					return values[0];
				}
				return values[num - 1];
			}
			if (n < values[0])
			{
				if (wrap)
				{
					return values[num - 1];
				}
				return values[0];
			}
			foreach (int num2 in values)
			{
				if (n < num2)
				{
					return num2;
				}
			}
			return values[0];
		}

		public static float Select(float n, float[] values, bool wrap)
		{
			int num = values.Length;
			if (n > values[num - 1])
			{
				if (wrap)
				{
					return values[0];
				}
				return values[num - 1];
			}
			if (n < values[0])
			{
				if (wrap)
				{
					return values[num - 1];
				}
				return values[0];
			}
			foreach (float num2 in values)
			{
				if (n < num2)
				{
					return num2;
				}
			}
			return values[0];
		}

		public static float Min(params float[] n)
		{
			return n.Min();
		}

		public static float Max(params float[] n)
		{
			return n.Max();
		}
	}
}

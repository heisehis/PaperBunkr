using System;
using System.Collections.Generic;

namespace cYo.Common
{
	public static class BitUtility
	{
		public static int SetMask(this int n, int mask, bool set = true)
		{
			if (!set)
			{
				return n & ~mask;
			}
			return n | mask;
		}

		public static int Clear(this int n, int mask)
		{
			return n.SetMask(mask, set: false);
		}

		public static int Flip(this int n, int mask)
		{
			return n.SetMask(mask, !n.IsSet(mask));
		}

		public static T SetMask<T>(this Enum n, T mask, bool set = true)
		{
			int num = Convert.ToInt32(n);
			int num2 = Convert.ToInt32(mask);
			return (T)(object)(set ? (num | num2) : (num & ~num2));
		}

		public static T Clear<T>(this Enum n, T mask)
		{
			return n.SetMask(mask, set: false);
		}

		public static T Flip<T>(this Enum n, T mask)
		{
			return n.SetMask(mask, !n.IsSet(mask));
		}

		public static bool IsSet(this int n, int mask, bool all)
		{
			if (all)
			{
				return (n & mask) == mask;
			}
			return (n & mask) != 0;
		}

		public static bool IsSet(this int n, int mask)
		{
			return n.IsSet(mask, all: true);
		}

		public static bool IsSet<T>(this Enum n, T mask, bool all = true)
		{
			int num = Convert.ToInt32(n);
			int num2 = Convert.ToInt32(mask);
			if (all)
			{
				return (num & num2) == num2;
			}
			return (num & num2) != 0;
		}

		public static bool IsNotSet<T>(this Enum n, T mask, bool all = true)
		{
			return !n.IsSet(mask, all);
		}
	}
}

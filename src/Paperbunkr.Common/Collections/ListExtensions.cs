using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using cYo.Common.Threading;

namespace cYo.Common.Collections
{
	public static class ListExtensions
	{
		public static bool ParallelEnabled = true;

		public static void Trim(this IList list, int length)
		{
			if (length > list.Count)
			{
				return;
			}
			if (length == 0)
			{
				list.Clear();
				return;
			}
			for (int num = list.Count - 1; num >= length; num--)
			{
				list.RemoveAt(num);
			}
		}

		public static IList<T> Randomize<T>(this IList<T> list, int seed = 0)
		{
			Random random = ((seed == 0) ? new Random() : new Random(seed));
			int count = list.Count;
			for (int i = 0; i < count; i++)
			{
				int index = random.Next(count - 1);
				int index2 = random.Next(count - 1);
				T value = list[index];
				list[index] = list[index2];
				list[index2] = value;
			}
			return list;
		}

		public static void AddRange<T>(this ICollection<T> list, IEnumerable<T> items)
		{
			foreach (T item in items)
			{
				list.Add(item);
			}
		}

		public static void AddRange<T, K>(this IDictionary<T, K> dict, IDictionary<T, K> values)
		{
			foreach (KeyValuePair<T, K> value in values)
			{
				dict[value.Key] = value.Value;
			}
		}

		public static T[] Sort<T>(this T[] array)
		{
			Array.Sort(array);
			return array;
		}

		public static IEnumerable<T> Recurse<T>(this IEnumerable list, Func<object, IEnumerable> getItems, bool bottomUp = false, int maxLevel = -1) where T : class
		{
			if (maxLevel == 0)
			{
				yield break;
			}
			foreach (object t in list)
			{
				T ti = t as T;
				if (ti != null && !bottomUp)
				{
					yield return ti;
				}
				IEnumerable enumerable = getItems?.Invoke(t);
				if (enumerable != null)
				{
					foreach (T item in enumerable.Recurse<T>(getItems, bottomUp, maxLevel - 1))
					{
						yield return item;
					}
				}
				if (ti != null && bottomUp)
				{
					yield return ti;
				}
			}
		}

		public static void Dispose(this IEnumerable list)
		{
			list?.OfType<IDisposable>().SafeForEach(delegate(IDisposable d)
			{
				d.Dispose();
			});
		}

		public static void Move(this IList list, int oldIndex, int newIndex)
		{
			if (oldIndex != newIndex)
			{
				object value = list[oldIndex];
				list.RemoveAt(oldIndex);
				if (newIndex > oldIndex + 1)
				{
					newIndex--;
				}
				list.Insert(newIndex, value);
			}
		}

		public static IEnumerable<T> Lock<T>(this IEnumerable<T> list, bool useSyncRoot = false)
		{
			ICollection collection = (useSyncRoot ? (list as ICollection) : null);
			using (ItemMonitor.Lock((collection == null) ? list : collection.SyncRoot))
			{
				foreach (T item in list)
				{
					yield return item;
				}
			}
		}

		public static IEnumerable<T> AsEnumerable<T>(params T[] data)
		{
			return data;
		}

		public static T Max<T>(this IEnumerable<T> items, Comparison<T> comparision)
		{
			return items.Aggregate((T a, T b) => (comparision(a, b) <= 0) ? b : a);
		}

		public static IEnumerable<T> AddFirst<T>(this IEnumerable<T> list, T item)
		{
			IEnumerable<T> enumerable = AsEnumerable<T>(item);
			if (list != null)
			{
				return enumerable.Concat(list);
			}
			return enumerable;
		}

		public static void ForEach<T>(this IEnumerable<T> list, Action<T> action)
		{
			if (list == null)
			{
				return;
			}
			foreach (T item in list)
			{
				action(item);
			}
		}

		public static void SafeForEach<T>(this IEnumerable<T> list, Action<T> action)
		{
			if (list == null)
			{
				return;
			}
			foreach (T item in list)
			{
				try
				{
					action(item);
				}
				catch (Exception)
				{
				}
			}
		}

		public static bool IsEmpty<T>(this IEnumerable<T> list)
		{
			if (list != null)
			{
				return !list.Any();
			}
			return true;
		}

		public static int FindIndex<T>(this IEnumerable<T> list, Predicate<T> predicate)
		{
			int num = 0;
			foreach (T item in list)
			{
				if (predicate(item))
				{
					return num;
				}
				num++;
			}
			return -1;
		}

		public static ParallelQuery<T> AsParallelSafe<T>(this IEnumerable<T> list)
		{
			if (!(list is ParallelQuery<T>))
			{
				return list.AsParallel();
			}
			return (ParallelQuery<T>)list;
		}
	}
}

using System;
using System.Collections.Generic;
using System.IO;

namespace cYo.Common.Compression.SevenZip
{
	public sealed class MultiExtractToStreamsCallback : IProgress, IArchiveExtractCallback
	{
		private readonly HashSet<int> wanted;
		private readonly IReadOnlyDictionary<int, long> knownSizes;
		private readonly Dictionary<int, byte[]> results = new Dictionary<int, byte[]>();
		private OutStreamWrapper current;
		private MemoryStream currentStream;
		private int currentIndex = -1;

		public MultiExtractToStreamsCallback(IEnumerable<int> indices, IReadOnlyDictionary<int, long> knownSizes = null)
		{
			wanted = new HashSet<int>(indices);
			this.knownSizes = knownSizes;
		}

		public IReadOnlyDictionary<int, byte[]> GetResults() => results;

		public void SetTotal(long total)
		{
		}

		public void SetCompleted(ref long completeValue)
		{
		}

		public int GetStream(int index, out ISequentialOutStream outStream, AskMode askExtractMode)
		{
			outStream = null;
			if (askExtractMode != AskMode.kExtract || !wanted.Contains(index))
			{
				return 0;
			}

			long size = knownSizes != null && knownSizes.TryGetValue(index, out long s) ? s : 0;
			currentStream = size > 0 && size < int.MaxValue
				? new MemoryStream(capacity: (int)size)
				: new MemoryStream();
			currentIndex = index;
			current = new OutStreamWrapper(currentStream);
			outStream = current;
			return 0;
		}

		public void PrepareOperation(AskMode askExtractMode)
		{
		}

		public void SetOperationResult(OperationResult resultEOperationResult)
		{
			if (current != null)
			{
				if (currentIndex >= 0 && currentStream != null)
				{
					results[currentIndex] = currentStream.Length == currentStream.Capacity
						? currentStream.GetBuffer()
						: currentStream.ToArray();
				}

				current.Dispose();
				current = null;
				currentStream = null;
				currentIndex = -1;
			}
		}
	}
}

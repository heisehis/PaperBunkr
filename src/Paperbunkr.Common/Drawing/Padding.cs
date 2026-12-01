namespace cYo.Common.Drawing
{
	public struct Padding
	{
		public int Left;
		public int Top;
		public int Right;
		public int Bottom;

		public Padding(int all)
		{
			Left = Top = Right = Bottom = all;
		}

		public Padding(int left, int top, int right, int bottom)
		{
			Left = left;
			Top = top;
			Right = right;
			Bottom = bottom;
		}

		public int Horizontal => Left + Right;

		public int Vertical => Top + Bottom;
	}
}

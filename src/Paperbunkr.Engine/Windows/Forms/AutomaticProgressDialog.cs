using System;

namespace cYo.Common.Windows.Forms
{
	[Flags]
	public enum AutomaticProgressDialogOptions
	{
		None = 0x0,
		EnableCancel = 0x1
	}

	public static class AutomaticProgressDialog
	{
		public static bool ShouldAbort { get; set; }

		public static int Value { get; set; }

		public static bool Process(object parent, string caption, string description, int timeToWait, Action executeMethod, AutomaticProgressDialogOptions options)
		{
			ShouldAbort = false;
			Value = 0;
			executeMethod?.Invoke();
			return !ShouldAbort;
		}
	}
}

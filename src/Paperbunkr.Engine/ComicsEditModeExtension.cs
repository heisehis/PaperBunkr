namespace cYo.Projects.ComicRack.Engine
{
	public static class ComicsEditModeExtension
	{
		public static bool IsLocalComic(this ComicsEditModes em)
		{
			return (em & ComicsEditModes.Local) != 0;
		}

		public static bool CanEditProperties(this ComicsEditModes em)
		{
			return (em & ComicsEditModes.EditProperties) != 0;
		}

		public static bool CanExport(this ComicsEditModes em)
		{
			return (em & ComicsEditModes.ExportComic) != 0;
		}
	}
}

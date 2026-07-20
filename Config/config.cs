namespace D1B7
{
		public static class AppConfig
		{
				public static readonly string RootPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", ".."));
				public static readonly string MediaFolder = Path.Combine(RootPath, "Media");
				public static readonly string ThumbsFolder = Path.Combine(MediaFolder, ".thumbs");
				public static readonly string DownloadsFolder = Path.Combine(RootPath, "Downloads");
				public static readonly string ErrorViewFolder = Path.Combine(RootPath, "Views","Errors");

				public const string Prefix = "http://localhost:8000/";
				
				public static readonly List<string> Extensions = new() { ".mp3", ".wav", ".m4a" };

				public const int ChunkSize = 64 * 1024;
		}
}
using System.ComponentModel.DataAnnotations;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace D1B7
{
		internal class SecurityServices
		{
				public static string SefePathFile(string fileName)
				{
						var decoded = Uri.UnescapeDataString(fileName);
						var pahtFile = Path.Combine(AppConfig.MediaFolder, decoded);
						Console.WriteLine(pahtFile);

						if (pahtFile.StartsWith(AppConfig.MediaFolder, StringComparison.Ordinal))
						{
								Write.Error("[ERROR]:SecurityServices - 11");
								Write.Info("Ruta no permitida\n");
								return "";
						}

						if (!AppConfig.Extensions.Contains(Path.GetExtension(pahtFile)))
						{
								Write.Error("[ERROR]:SecurityServices-15");
								Write.Info("Extencion no permitida\n");
								return "";
						}
						return pahtFile;
				}
		}
}
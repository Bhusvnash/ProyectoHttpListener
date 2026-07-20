using System;
using System.Collections.Generic;
using System.Text;

namespace D1B7
{
		class Write
		{
				public static void Error(string txt)
				{
						Console.ForegroundColor = ConsoleColor.Red;
						Console.Write(txt);
						Console.ResetColor();
				}
				public static void Warning(string txt)
				{
						Console.ForegroundColor = ConsoleColor.Yellow;
						Console.Write(txt);
						Console.ResetColor();
				}
				public static void Info(string txt)
				{
						Console.ForegroundColor = ConsoleColor.White;
						Console.Write(txt);
						Console.ResetColor();
				}
				public static void Aprove(string txt)
				{
						Console.ForegroundColor = ConsoleColor.Green;
						Console.Write(txt);
						Console.ResetColor();
				}
	
		}
}

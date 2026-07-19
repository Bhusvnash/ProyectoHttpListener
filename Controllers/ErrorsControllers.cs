using System;
using System.Collections.Generic;
using System.Net;
using System.Text;

namespace D1B7
{
		internal class HttpErrors
		{
				public static async Task NotFound(HttpListenerContext context)
				{
						context.Response.StatusCode = 404;
						context.Response.ContentType = "text/html;charset=utf-8";
						Console.Write(Path.Combine(AppConfig.ViewFolder, "404.html"));
						byte[] rpt = await File.ReadAllBytesAsync(
								Path.Combine(AppConfig.ViewFolder,"Errors","404.html"));
						context.Response.ContentLength64 = rpt.Length;
						await context.Response.OutputStream.WriteAsync(rpt, 0, rpt.Length);
						context.Response.Close();
				}
				public static async Task InternalError(HttpListenerContext context)
				{
					context.Response.StatusCode = 500;
					context.Response.ContentType = "text/html;charset=utf-8";
					byte[] rpt = await File.ReadAllBytesAsync(
							Path.Combine(AppConfig.ViewFolder,"Errors","500.html"));
					context.Response.ContentLength64 = rpt.Length;
					await context.Response.OutputStream.WriteAsync(rpt, 0, rpt.Length);
					context.Response.Close();
				}
		}
}

using System;
using System.Collections.Generic;
using System.Net;
using System.Text;

namespace D1B7
{
		internal class Router
		{
				/*
				 Router = if path.existence else  404
				 */

				public static async void Dispatch(HttpListenerContext context)
				{
						var paht = context.Request.Url?.AbsolutePath ?? "";
						switch (paht)
						{
								case "/" or "/index.html":
										await SongsController.HandleIndex(context);
										break;

								default:
									await	HttpErrors.NotFound(context);
										break;
						}
				}
		}
		internal class HttpErrors
		{
				public static async  Task NotFound(HttpListenerContext context)
				{
						context.Response.StatusCode = 404;
						context.Response.ContentType = "text/html;charset=utf-8";
						byte[] rpt = await File.ReadAllBytesAsync(
								Path.Combine(AppConfig.ErrorViewFolder, "404.html"));
						context.Response.ContentLength64 = rpt.Length;
						await context.Response.OutputStream.WriteAsync(rpt, 0, rpt.Length);
						context.Response.Close();
				}
		}
}

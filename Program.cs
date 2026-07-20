using System.Formats.Tar;
using System.Net;
using System.Security.Principal;
using System.Xml;

namespace D1B7
{
		class Program
		{
				public static async Task Main()
				{
						var server = new HttpListener();
						server.Prefixes.Add(AppConfig.Prefix);
						server.Start();
						Write.Aprove($"Server corriendo en \n\t {AppConfig.Prefix}");
						while (true)
						{
								var context = await server.GetContextAsync();
								Write.Aprove($"\n[{context.Request.UserHostAddress}][{context.Request.HttpMethod}]");
								Write.Info($"->{context.Request?.Url?.PathAndQuery}");
								_ = Task.Run(async () => Router.Dispatch(context));
						}
				}
		}
}
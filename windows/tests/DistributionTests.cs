using System;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using LumeDrive;
internal static class DistributionTests
{
    private static int checks;
    private static void Check(bool value,string label){if(!value)throw new Exception(label);checks++;Console.WriteLine("PASS "+label);}
    public static int Main(string[] args)
    {
        string app=AppDomain.CurrentDomain.BaseDirectory;
        string root=Path.Combine(Path.GetTempPath(),"lume-distribution-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try
        {
            Check(!File.Exists(Path.Combine(app,"ConfigureTelegram.exe")),"Distribution has no setup executable");
            Check(!File.Exists(Path.Combine(app,"telegram/application.dpapi")),"Distribution has no Windows-bound application configuration");
            Check(!Directory.Exists(Path.Combine(app,"data")),"Distribution has no user data");
            var registration=new TelegramApplicationStore(app);
            Check(registration.Exists,"Embedded application registration discovered");
            var value=registration.Load();Check(value.ApiId>0&&value.ApiHash.Length==32,"Embedded registration validates without DPAPI or a session");
            if(args.Length==1)
            {
                var previous=Assembly.ReflectionOnlyLoadFrom(Path.GetFullPath(args[0]));
                using(var resource=previous.GetManifestResourceStream("LumeDrive.Telegram.Application.json"))
                using(var reader=new StreamReader(resource))
                {
                    var identity=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(reader.ReadToEnd());
                    Check(Convert.ToInt32(identity["ApiId"])==value.ApiId&&Convert.ToString(identity["ApiHash"])==value.ApiHash,"Application registration preserved from previous distribution; no values logged");
                }
            }
            var accounts=new TelegramAccounts(root);Check(accounts.List().Count==0,"Clean user starts with no accounts");
            Check(accounts.ResolveApplication(registration).ApiId==value.ApiId,"Phone login resolves bundled application identity for new user");
            using(var bridge=new TelegramBridge(root,app))
            {
                Check(ProtocolJson.Text(bridge.CallAsync("status").GetAwaiter().GetResult(),"state")=="disconnected","Packaged bridge responds offline");
                var process=(Process)typeof(TelegramBridge).GetField("process",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(bridge);
                Check(string.Equals(process.MainModule.FileName,Path.Combine(app,"runtime","node.exe"),StringComparison.OrdinalIgnoreCase),"Helper uses packaged runtime, independent of PATH or installed Node");
                bridge.Cancel();Check(!bridge.IsRunning,"Packaged helper closes cleanly");
            }
            Check(!File.Exists(Path.Combine(root,"telegram-accounts.dpapi")),"Offline validation creates no account or authentication session");
            Console.WriteLine("PASS "+checks+" distribution checks; no Telegram connection or credential values logged.");return 0;
        }
        catch(Exception){Console.Error.WriteLine("Distribution validation failed; credential values omitted.");return 1;}
        finally{Directory.Delete(root,true);}
    }
}

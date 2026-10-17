using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace LumeDrive
{
    public sealed class AppLanguage
    {
        public string Code {get;set;}
        public string Name {get;set;}
        public string Culture {get;set;}
        public override string ToString(){return Name;}
    }
    public static class L
    {
        public static readonly AppLanguage[] Languages={
            new AppLanguage{Code="pt",Name="PT · Português",Culture="pt-PT"},new AppLanguage{Code="en",Name="EN · English",Culture="en-GB"},
            new AppLanguage{Code="es",Name="ES · Español",Culture="es-ES"},new AppLanguage{Code="fr",Name="FR · Français",Culture="fr-FR"},
            new AppLanguage{Code="hi",Name="HI · हिन्दी",Culture="hi-IN"},new AppLanguage{Code="ar",Name="AR · العربية",Culture="ar-SA"},
            new AppLanguage{Code="zh",Name="ZH · 中文（简体）",Culture="zh-CN"},new AppLanguage{Code="bn",Name="BN · বাংলা",Culture="bn-BD"},
            new AppLanguage{Code="ru",Name="RU · Русский",Culture="ru-RU"},new AppLanguage{Code="id",Name="ID · Bahasa Indonesia",Culture="id-ID"}};
        private static readonly Dictionary<string,string[]> catalog=Load();
        private static string preference;
        private static string code="en";
        public static string Code {get{return code;}}
        public static event Action Changed;
        public static IEnumerable<string> Keys {get{return catalog.Keys;}}
        private static Dictionary<string,string[]> Load()
        {
            var result=new Dictionary<string,string[]>(StringComparer.Ordinal);
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("translations.tsv"))
            using(var reader=new StreamReader(stream,Encoding.UTF8))
            {string line;while((line=reader.ReadLine())!=null){if(line.Length==0||line.StartsWith("#"))continue;var values=line.Split('\t').Select(x=>x.Replace("\\n","\n")).ToArray();if(values.Length!=10||values.Any(string.IsNullOrWhiteSpace)||result.ContainsKey(values[0]))throw new InvalidDataException("Invalid translation catalog.");result.Add(values[0],values);}}
            return result;
        }
        public static bool Contains(string key){return catalog.ContainsKey(key);}
        public static string T(string key){string[] row;return catalog.TryGetValue(key,out row)?row[Array.FindIndex(Languages,x=>x.Code==Code)]:key;}
        public static string F(string key,params object[] args){return string.Format(CultureInfo.CurrentCulture,T(key),args);}
        public static void Initialize(string root){preference=Path.Combine(root,"language.txt");if(File.Exists(preference)){AtomicFile.ValidatePath(preference);if(new FileInfo(preference).Length>16)throw new InvalidDataException("Invalid language preference.");Set(File.ReadAllText(preference).Trim(),false);}else Set("en",false);}
        public static void Set(string code,bool persist=true)
        {
            var language=Languages.FirstOrDefault(x=>x.Code==code);if(language==null)throw new ArgumentException("Unsupported language.");
            if(persist&&preference!=null)AtomicFile.Write(preference,Encoding.UTF8.GetBytes(code));
            L.code=code;var culture=new CultureInfo(language.Culture);System.Threading.Thread.CurrentThread.CurrentCulture=culture;System.Threading.Thread.CurrentThread.CurrentUICulture=culture;if(Changed!=null)Changed();
        }
        public static string Error(Exception error)
        {
            if(Contains(error.Message))return T(error.Message);
            if(catalog.Values.Any(row=>row.Contains(error.Message)))return error.Message;
            var remote=error as TelegramFailure;
            if(remote!=null&&remote.Code=="SHARE_UNCERTAIN")return T("Resultado da partilha incerto. Confirma na conversa de destino antes de repetir.");
            if(remote!=null&&remote.Code=="SHARE_NOT_SENT")return T("A partilha não foi enviada. Atualiza os destinos e verifica as permissões.");
            if(remote!=null&&remote.Code=="STORAGE_CREATION_UNCERTAIN")return T("Não foi possível confirmar a criação do canal. Usa Preparar canal Lume Drive ou escolhe um canal existente.");
            if(remote!=null&&remote.Code.StartsWith("STORAGE_NOT_CREATED_",StringComparison.Ordinal))return T("O Telegram recusou a criação do canal. Podes tentar Preparar canal Lume Drive mais tarde ou escolher um canal existente.")+" ("+remote.Code.Substring("STORAGE_NOT_CREATED_".Length)+")";
            if(remote!=null&&remote.Code=="STORAGE_CHOICE_REQUIRED")return T("Seleciona o canal privado existente.");
            if(remote!=null&&remote.Code=="STORAGE_INVALID")return T("O canal deve ser privado, permitir publicação e ter eliminação automática desativada.");
            if(remote!=null){switch(remote.Code){case "CODE_INVALID":return T("Código incorreto.");case "CODE_EXPIRED":return T("O código expirou. Pede um novo código.");case "PASSWORD_INVALID":return T("Palavra-passe incorreta.");case "SESSION_INVALID":return T("Sessão inválida. Liga novamente a conta.");case "RATE_LIMIT":return T("O Telegram pediu uma pausa. Tenta mais tarde.");case "TRANSFER_FAILED":case "UPLOAD_UNCERTAIN":case "TIMEOUT":return T("Resultado do envio incerto. Verifica o histórico antes de repetir.");case "API_INVALID":case "RUNTIME_MISSING":case "DEPENDENCY_MISSING":return T("A aplicação precisa de configuração antes de ligar ao Telegram.");}}
            if(error is System.Security.Cryptography.CryptographicException)return T("Não foi possível abrir os dados protegidos neste Windows.");
            if(error is UnauthorizedAccessException||error is IOException)return T("Não foi possível aceder aos dados. Verifica o nome, o espaço livre e as permissões.");
            return T("Não foi possível concluir a operação. Verifica a seleção e tenta novamente.");
        }
    }
}

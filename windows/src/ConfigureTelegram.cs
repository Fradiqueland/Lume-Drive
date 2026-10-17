using System;
using LumeDrive;

internal static class ConfigureTelegram
{
    private static string ReadHidden()
    {
        var value=new System.Text.StringBuilder();
        while(true){var key=Console.ReadKey(true);if(key.Key==ConsoleKey.Enter){Console.WriteLine();return value.ToString();}if(key.Key==ConsoleKey.Escape)throw new OperationCanceledException();if(key.Key==ConsoleKey.Backspace){if(value.Length>0)value.Length--;}else if(!char.IsControl(key.KeyChar)&&value.Length<128)value.Append(key.KeyChar);}
    }
    public static int Main()
    {
        try
        {
            Console.WriteLine("Lume Drive — preparação da aplicação Telegram neste Windows");
            Console.WriteLine("Ferramenta do responsável da aplicação. Os utilizadores entram apenas com telefone, código e eventual palavra-passe.");
            Console.WriteLine("Regista a aplicação em my.telegram.org > API development tools. Não uses credenciais de outras aplicações.");
            Console.WriteLine("Os valores ficam protegidos para este utilizador Windows. Não é iniciada nenhuma ligação ao Telegram.");
            var store=new TelegramApplicationStore(AppDomain.CurrentDomain.BaseDirectory);
            if(store.Exists){Console.Write("Substituir configuração existente, mantendo backup? Escreve SIM: ");if(Console.ReadLine()!="SIM")return 0;}
            Console.Write("API ID da aplicação: ");int id;if(!int.TryParse(Console.ReadLine(),out id)||id<=0)throw new ArgumentException("API ID inválido.");
            Console.Write("API hash da aplicação (entrada oculta; Esc cancela): ");string hash=ReadHidden().Trim();
            store.Save(new TelegramApplicationCredentials{ApiId=id,ApiHash=hash});
            Console.WriteLine("Configuração guardada. Fecha e volta a abrir a janela Telegram do Lume Drive.");Console.WriteLine("Prime Enter para terminar.");Console.ReadLine();return 0;
        }
        catch(OperationCanceledException){return 0;}
        catch(Exception){Console.Error.WriteLine("Não foi possível guardar a configuração. Verifica os valores, a pasta da aplicação e as permissões. Nenhuma ligação foi iniciada.");return 1;}
    }
}

# Lume Drive — Windows e macOS

Criado por Antonio Fradique. Mais produtos: https://AntonioFradique.net

Repositório privado das aplicações para computadores Windows e Mac. A distribuição gratuita da aplicação não torna automaticamente público o código-fonte.

| Pasta | Conteúdo | Estado |
|---|---|---|
| `windows/` | Aplicação WPF, integração Telegram, testes, traduções, ajuda em 10 idiomas e ferramentas de distribuição | 0.7.2 |
| `macos/` | Aplicação Electron, integração Telegram, testes, traduções, ajuda e compilação Intel/Apple Silicon/Universal | 0.8.0-beta.1; validação nativa pendente |
| `.github/workflows/` | Compilação e testes manuais em Windows e macOS | Sem publicação automática |

## Windows

Requer Windows x64, .NET Framework, Windows SDK e Node.js 24.14.1 para desenvolvimento. Na pasta `windows/telegram`, executar `npm ci --ignore-scripts` e `npm test`. Depois executar `windows/build.ps1`. As instruções de distribuição e histórico estão em `windows/README.md` e `windows/build-distribution.ps1`.

## macOS

Requer macOS 13 ou superior. Universal significa uma aplicação para computadores Intel e Apple Silicon; não é uma aplicação iOS. Na pasta `macos/`, executar `npm ci --ignore-scripts`, `node node_modules/electron/install.js` e `npm test`. Num Mac, `node build-mac.cjs` prepara as duas arquiteturas e `node build-universal.cjs` combina-as. Consultar `macos/BUILD-MAC.txt` e `macos/UNIVERSAL-NEXT-STEPS.txt`.

O workflow Mac é manual e necessita da identificação de aplicação Telegram em `LUME_APPLICATION_REGISTRATION`, configurada como segredo do repositório. Os utilizadores finais entram com telefone, código e 2FA. A identificação do editor não deve ser confundida com sessões de utilizadores.

## Dados e distribuição

O repositório contém fontes, testes sintéticos, dependências fixadas, documentação e ferramentas de compilação. Contas autenticadas, ficheiros pessoais, bibliotecas, segredos e cópias locais de dependências não são versionados. Executáveis e ZIPs pertencem aos artefactos de compilação ou às Releases, não ao histórico do código. As bibliotecas de terceiros são instaladas pelas versões dos ficheiros de bloqueio.

Os ZIPs Mac existentes são beta e não possuem assinatura Developer ID nem notarização Apple. Ainda faltam testes nativos, persistência no Porta-chaves e testes reais autorizados no Telegram. O limite atual de envio é 512 MiB por ficheiro. Não apresentar a preparação Universal como uma versão final validada antes de existirem esses resultados.

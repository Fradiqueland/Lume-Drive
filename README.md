# Lume Drive - Windows e macOS

Criado por Antonio Fradique. Mais produtos: https://AntonioFradique.net

Repositório privado das aplicações para computadores Windows e Mac. A distribuição gratuita da aplicação não torna automaticamente público o código-fonte.

| Pasta | Conteúdo | Versão |
|---|---|---|
| windows/ | Aplicação WPF, integração Telegram, testes, traduções, ajuda em 10 idiomas e ferramentas de distribuição | 0.7.2 |
| macos/ | Aplicação Electron e distribuição Universal para Intel e Apple Silicon | 0.8.0 |
| .github/workflows/ | Compilação e testes manuais em Windows e macOS | Sem publicação automática |

## Windows

Requer Windows x64, .NET Framework e Windows SDK para compilar. Na pasta windows/telegram, executar npm ci --ignore-scripts e npm test. Depois executar windows/build.ps1. Consultar windows/README.md e windows/build-distribution.ps1 para distribuição.

## macOS

Requer macOS 13 ou superior. A distribuição Universal contém Intel e Apple Silicon na mesma aplicação.
Na pasta macos, executar npm ci --ignore-scripts, node node_modules/electron/install.js e npm test. Num Mac, node build-mac.cjs prepara as duas arquiteturas e node build-universal.cjs combina-as, assina a integridade localmente e gera o ZIP com instruções e SHA-256.
Consultar macos/BUILD-MAC.txt. O workflow manual verifica o pacote em macOS 15 nas duas arquiteturas, incluindo arranque, interface e cofre cifrado fictício após reinício e mudança de pasta.

A compilação utiliza a identificação de aplicação Telegram do editor em LUME_APPLICATION_REGISTRATION, como segredo do repositório. Os utilizadores entram com telefone, código e 2FA.

## Dados e distribuição

Fontes, testes sintéticos, dependências fixadas, documentação e ferramentas de compilação estão no repositório. Contas autenticadas, ficheiros pessoais, bibliotecas e segredos ficam fora do controlo de versões. Os ZIPs e executáveis são produtos da compilação.

A versão Mac não tem assinatura Developer ID nem notarização Apple; o sistema pode bloquear o primeiro arranque. Os testes nativos não estabeleceram ligação real ao Telegram. O limite atual é 512 MiB por ficheiro. As pastas organizam a biblioteca local e não são recriadas como pastas no canal Telegram.

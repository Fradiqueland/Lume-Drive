## Interface 0.7.2

Removida a entrada Pastas do menu lateral. A vista continua acessível pelo cartão Pastas na área principal.

## Interface 0.7.1

0.7.1: O menu + Novo inclui Adicionar conta Telegram e abre diretamente o formulário de telefone, sem ligação automática. O tema escuro é o predefinido nas novas utilizações; uma escolha de tema já guardada é preservada.

## Interface 0.7.0

Layout WPF baseado nas referências visuais do utilizador: navegação lateral clara, pesquisa superior, painéis arredondados, botões azuis e detalhes recolhidos sem seleção. Definições organiza contas/canais, backup local manual, temas claro/escuro/sistema, contagens locais e autoria. A preferência de aparência fica no perfil Windows. A consulta de contas é local e read-only; não autentica nem contacta Telegram. As ações existentes de gestão e backup abrem as respetivas janelas. Não há cálculo fictício de armazenamento cloud, backup automático nem verificador de atualizações sem serviço.

## Entrega 0.7.0 — apresentação multimédia e envio de seleções

O envio mostra progresso real por ficheiro e total ponderado pelos bytes, com fases de preparação, transferência e confirmação. O total fica abaixo de 100% até à confirmação de todos os recibos. As mensagens de progresso usam o protocolo local com validação do pedido, tamanho, ordem e prazo global; nunca contêm caminhos ou credenciais.

O envio deixava todos os ficheiros como application/octet-stream com forceFile=true. Agora a cópia temporária já verificada é analisada por assinatura e metadados, num worker limitado a 15 segundos e 96 MiB de heap. Áudio reconhecido recebe DocumentAttributeAudio; MP4/H.264 válido recebe DocumentAttributeVideo com dimensões e duração. Imagens reconhecidas e PDF recebem MIME correto. Conteúdos desconhecidos/inválidos conservam o envio como documento. Não há conversão dos bytes nem promessa de streaming; tamanho, SHA-256 e formato do catálogo remoto mantêm-se compatíveis.

Envios anteriores não são alterados nem reenviados automaticamente. Os atributos do ficheiro exigem um novo upload explícito, preservando a mensagem antiga. O cliente Telegram decide a apresentação, reprodução e partilha, e gere a sua cache. A limpeza da cache do Telegram oficial não pode ser controlada pelo Lume Drive. Dentro do Lume Drive, as ações remotas ficam fixas no rodapé, identificam o ficheiro selecionado e ficam inativas durante operações. A visualização continua a usar uma cópia temporária integral, eliminada ao fechar.

O cartão Pastas está junto de Documentos/Imagens/Multimédia, conta as pastas ativas e abre a respetiva vista. A biblioteca permite seleção múltipla com Ctrl/Shift para envio. Selecionar pastas expande todos os ficheiros das subpastas, exceto a lixeira; seleções sobrepostas são deduplicadas por ID. Pastas vazias não selecionam ficheiros alheios. A confirmação mostra a lista completa com caminhos lógicos, conta, canal e total. O envio não recria pastas no canal.

UploadBatch centraliza validação de fontes e execução sequencial. Todo o lote passa na verificação de fontes e capacidade do histórico antes da primeira publicação. Cada envio persiste a intenção, confirma o recibo e retira apenas esse ficheiro da seleção. Falha, cancelamento ou resultado incerto param o lote; não há retoma automática. O histórico conserva 1000 envios e cada ficheiro 512 MiB. Ações que atuavam apenas no primeiro elemento ficam ocultas na seleção múltipla; o botão direito preserva a seleção. Não foram acrescentados movimento/eliminação em lote.

Dependências locais de metadados: music-metadata 12.2.1 e file-type 21.3.4, versões fixas e licenças incluídas. Auditoria npm sem vulnerabilidades conhecidas na execução desta entrega. Não é necessário ffmpeg no computador do utilizador; foi usado apenas para gerar os pequenos testes sintéticos de MP3 e MP4.

Validação offline: 38 testes do adaptador incluindo construtores Telegram reais e conteúdo preservado; 17 verificações de lote, incluindo recusa parcial, recibo inválido, cancelamento, origem ausente e bloqueio de repetição incerta; 31 verificações WPF de organização/seleção; 5197 verificações de integração local/traduções. Sem autenticação, envio, alteração de canais ou leitura de ficheiros pessoais.

## Entrega 0.6.0 — referências, pastas e lixeira

Novas importações e arrastos do Explorador criam referências aos originais por predefinição; apenas o catálogo cresce. A opção de cópia local no diálogo Importar mantém a importação anterior. Usar ficheiro original permite converter uma cópia em blobs, ou religar uma referência movida, verificando tamanho e SHA-256. A origem fica bloqueada contra escrita e eliminação durante a conversão; apenas a cópia pertencente à biblioteca é removida após persistir o novo catálogo. Não existe limpeza automática de cópias antigas sem indicação do original.

Referências ausentes não impedem a abertura da biblioteca. Ao selecionar um ficheiro indisponível, os detalhes avisam que mover/apagar o original ou desligar a unidade afeta o acesso local, mas não elimina cópias já enviadas ao Telegram. O aviso é condicional e não comprova um envio; indica Atualizar / verificar envios. A disponibilidade do selecionado é revista a cada cinco segundos com a janela ativa e ao voltar à janela. Alterações no conteúdo são rejeitadas antes de exportar, fazer backup ou enviar. Os caminhos originais ficam apenas no catálogo local; o adaptador resolve o ID registado e envia os metadados de conteúdo habituais, sem o caminho.

Pastas lista as pastas ativas, incluindo subpastas, excluindo árvores arquivadas ou no lixo. Arrastar um elemento da biblioteca para uma pasta move apenas a organização local; um arrasto externo adiciona referências após confirmação. Ciclos, colisões e destinos indisponíveis são rejeitados. O menu do botão direito seleciona o elemento e usa os mesmos manipuladores e ações visíveis do painel de detalhes.

Apagar definitivamente está disponível na lixeira e pede confirmação. Remove toda a subárvore, incluindo grupos anteriormente enviados ao lixo, e apenas blobs pertencentes aos itens eliminados. Não apaga originais externos, backups nem ficheiros no Telegram. A intenção de limpeza é persistida antes de apagar bytes; o catálogo de recuperação é atualizado primeiro. Ficheiros bloqueados ficam pendentes para nova limpeza no arranque. Não apaga blobs desconhecidos.

Backup manual inclui os bytes das referências disponíveis, sem preencher blobs, e restaura cópias independentes. Originais ausentes/alterados fazem o backup falhar sem arquivo incompleto. Backups que tentam introduzir referências externas são recusados. O envio para Telegram conserva uma cópia temporária verificada durante a operação e limpa-a no fim. A visualização remota mantém o comportamento temporário da versão anterior. A organização de pastas permanece local.

Compatibilidade: bibliotecas com referências exigem 0.6.0 ou posterior. Preservar data ao atualizar; o perfil de contas continua fora da pasta do programa. Distribuição portátil com documentação e interface em dez idiomas, inglês predefinido. Nenhum ficheiro real, sessão real ou canal Telegram foi alterado durante os testes.

Validação local: 82 verificações do armazenamento, 20 de backup, 28 de referências/backup, 4608 de integração local e traduções, 35 testes do adaptador com cliente simulado, 31 do perfil persistente, 35 de visualização/partilha e 25 de organização WPF. As verificações não comprovam transferências reais no Telegram.

## Entrega 0.5.1 — contas preservadas em atualizações portáteis

O programa continua em ZIP, sem instalador. Apenas o perfil de contas e o histórico de criação de canais passam para `%LOCALAPPDATA%\LumeDrive\profile`, protegido com DPAPI para o utilizador Windows. O perfil tem um bloqueio exclusivo entre versões. A biblioteca, os downloads, a cache temporária e os históricos de transferência continuam em `data` ao lado do executável; não são movidos automaticamente.

Na primeira abertura, contas locais são copiadas para um perfil ainda inexistente, sob o bloqueio da biblioteca. O botão Recuperar contas de uma versão anterior permite selecionar outra pasta antiga e importar apenas contas em falta, preservando sessões, nomes, seleção e canais atuais. A origem é validada em modo de leitura e não é apagada. Uma versão antiga aberta impede a recuperação manual. Um perfil vazio já persistido é autoritativo: contas removidas não voltam automaticamente. Intenções de criação pendentes são preservadas antes da publicação das sessões; falhas deixam um estado conservador e permitem nova tentativa explícita.

Primeira atualização: fechar a versão antiga, abrir o novo ZIP extraído e recuperar as contas da pasta antiga antes de a apagar. Depois, escolher a conta e ligar. Se a sessão original já foi apagada ou foi revogada no Telegram, é necessária nova autenticação. Preservar a pasta data ou criar um backup para manter os ficheiros locais. As contas não são incluídas nos backups nem no pacote distribuído. Nenhuma sessão real foi migrada durante o desenvolvimento; testes usam apenas sessões artificiais e não acedem ao Telegram.

O executável continua sem assinatura digital. Ser portátil não garante ausência de avisos SmartScreen. Não houve instalação, contratação de certificado nem alteração das proteções do Windows.

## Entrega 0.5.0

Na lista do canal, Visualizar / reproduzir descarrega uma cópia temporária completa, verifica tamanho e SHA-256 e abre um visualizador interno. Não é streaming nem uma importação na biblioteca. Áudio/vídeo suportado pelos codecs Windows fecha no fim; texto, imagens e PDF são fechados pelo utilizador. Ao fechar, os recursos são libertados e a cópia é apagada. Falhas de limpeza são apresentadas e a cache identificada é limpa no próximo arranque, sob o bloqueio exclusivo da biblioteca. Uma cópia guardada explicitamente é preservada; nunca se executam ficheiros remotos nem se abrem automaticamente aplicações externas.

Guardar cópia permite escolher um destino permanente sem substituir ficheiros existentes. Partilhar no Telegram encaminha uma cópia para uma conversa escolhida e confirmada, sem download local; não mantém a legenda técnica do Lume Drive. O histórico de intenção impede repetição automática após resultado incerto. Copiar ligação copia a ligação privada à mensagem; o destinatário necessita de acesso ao canal.

Limites: imagens 20 MiB, PDF 32 MiB, texto 200000 caracteres, áudio/vídeo conforme codecs Windows. Mantém-se o limite geral de 512 MiB e uma transferência de cada vez. A seleção de destinatários abrange até 200 conversas. Cache temporária e histórico de partilha não entram no backup local. Não foi implementada a sincronização de pastas com um índice no canal.

Compilação usa .NET Framework e metadados Windows SDK instalados. PDF usa o motor nativo Windows.Data.Pdf; não exige um visualizador externo nem instala dependências no computador do utilizador. Testes usam ficheiros artificiais, o visualizador Windows real e cliente Telegram simulado; não comprovam autenticação, transferências ou partilha com uma conta real.

## Correção 0.4.1

Criação automática do canal privado Lume Drive após autenticação numa conta sem destino guardado. A pesquisa é agora separada da criação: uma falha de consulta não deixa uma intenção de criação pendente. As recusas explícitas do Telegram libertam a intenção; erros de transporte mantêm-na para impedir canais duplicados. O pedido de criação omite o TTL opcional; uma eliminação automática herdada é desativada apenas no canal acabado de criar, antes da validação e seleção. A escolha manual de outro canal mantém-se disponível.

Preparar canal Lume Drive recupera tentativas antigas: procura primeiro o canal; se uma tentativa anterior ficou incerta e não for encontrado, pede confirmação antes de voltar a criar. Não limpar manualmente o histórico de criação. Mensagens de erro distinguem recusa do Telegram e resultado incerto.

Validação: testes de orquestração com pesquisa falhada, recusa explícita, criação, persistência e recuperação; testes do adaptador com construtores reais e cliente simulado. Não foi feita ligação real ao Telegram.

## Entrega 0.4.0

Backup local manual no menu: criar um ZIP no local escolhido ou restaurar numa nova pasta, preservando dados atuais. Inclui catálogo e conteúdos locais (incluindo favoritos, arquivo, lixo e pastas vazias). Não inclui contas, sessões, configurações ou ficheiros exclusivamente no Telegram; não descarrega automaticamente. O ZIP não é cifrado. Limites: 100 GiB, 10000 elementos na biblioteca final; restauração requer espaço para duas cópias do conteúdo.

Após autenticação explícita, uma conta sem destino guardado procura ou cria um canal privado dedicado. O destino existente é preservado. A criação tem intenção persistida antes do pedido e não é repetida automaticamente após resultado incerto; nesses casos é possível descobrir ou escolher o canal existente. A descoberta abrange até 500 conversas e 100 canais próprios. O marcador na descrição identifica o canal mesmo se for renomeado; retirar esse marcador impede a identificação numa instalação nova.

Novas instalações começam em inglês; preferências de idioma existentes são preservadas. Documentação e interface em dez idiomas. Validação local com dados artificiais; sem autenticação ou operações reais no Telegram. Para atualizar, fechar a aplicação e preservar data e configurações existentes.

### Histórico anterior

# Lume Drive — código de desenvolvimento e distribuição 0.3.1

## Pacote pronto para partilhar

A entrega `LumeDrive-0.3.1-Para-Partilhar.zip` é construída separadamente deste diretório de desenvolvimento. Inclui a identificação da aplicação como recurso do executável e Node.js 24.14.1 x64 com a sua licença. Não inclui `ConfigureTelegram.exe`, `application.dpapi`, pasta `data`, sessões, contas, nomes de canais pessoais ou backups. Os utilizadores entram com telefone, código e eventual 2FA, sem configurar APIs. Esta revisão não realizou autenticação nem transferências reais.

Partilhar o ZIP original, não uma pasta já utilizada: ao usar a aplicação, esta cria `data` com os dados desse utilizador. A configuração local DPAPI, quando presente numa instalação existente, mantém precedência sobre o registo integrado; uma configuração corrompida ou principal em falta com backup não provoca mudança silenciosa de identidade. Sessões existentes mantêm a identificação usada na sua autenticação.

O identificador API integrado é da aplicação e não autentica sozinho a conta pessoal do responsável. Pode ser extraído de um executável distribuído; não é tratado como proteção de uma sessão privada. A preparação copia apenas os campos `ApiId` e `ApiHash` da configuração explicitamente selecionada, nunca o cofre de contas. O ficheiro temporário do recurso é removido após a compilação, inclusive se falhar.

Preparação reproduzível: `build-distribution.ps1` recebe `RegistrationPath`, `NodeArchive`, `BuildDirectory` e `OutputDirectory`; exige diretórios novos e o arquivo oficial Node 24.14.1 com SHA-256 fixado. As credenciais não são escritas em comandos nem em relatórios. O build normal sem `BundledRegistrationFile` continua a ser um build de desenvolvimento sem registo integrado. Os passos de configuração manual abaixo aplicam-se apenas a esse build de desenvolvimento e à entrega histórica 0.3.

Validação 0.3.1: 11 verificações da distribuição relocada, 86 verificações do host e 3174 da matriz linguística (3260 no total), 22 testes do adaptador e 58 verificações WPF. O teste de distribuição usou uma pasta com espaços, sem dados nem configuração DPAPI, confirmou o caminho do Node incluído e fez apenas pedidos offline. A interface com o botão de telefone disponível foi renderizada e inspecionada. Não foi testado um segundo computador nem uma conta Telegram real. Evidência nova em `../distribution-verification-v0.3.1/`. A evidência abaixo e em `evidence/` descreve a revisão anterior.

Aplicação Windows original inspirada nas funcionalidades anunciadas pelo TeleDrive. Inclui uma biblioteca local e uma primeira integração Telegram. Não reproduz todas as funções do TeleDrive.

## Abrir e ligar

1. Abrir `LumeDrive.exe` a partir desta pasta. No pacote ZIP, extrair primeiro a pasta completa.
2. Usar **Importar** ou arrastar ficheiros/pastas para criar cópias na biblioteca. Os originais são preservados. O botão de exemplos cria apenas ficheiros artificiais locais.
3. Abrir **Telegram** na barra lateral. A janela não inicia ligações automaticamente.
4. Introduzir apenas o número da conta com indicativo internacional.
5. Premir **Continuar com o telefone**, introduzir o código e, se solicitado, a palavra-passe de verificação em dois passos. Não enviar códigos, palavras-passe ou sessões para o chat.
6. Criar um canal **privado** no Telegram, sem eliminação automática. Na aplicação, premir **Atualizar canais privados**, escolher o canal e **Usar canal selecionado**. A escolha fica guardada separadamente para cada conta quando a sessão é guardada. A aplicação não cria canais nesta versão.
7. Escolher um ficheiro e **Enviar para o canal privado…**. Cada envio exige confirmação com a conta, canal, nome e tamanho.
8. **Atualizar / verificar envios** lista os documentos enviados pelo Lume Drive. **Mais antigos** percorre o histórico. **Guardar selecionado na biblioteca…** descarrega e verifica os bytes antes de publicar a cópia local.

O destino é um **canal privado dedicado**, previamente escolhido. Sem essa escolha, os envios ficam bloqueados. Antes de listar, descarregar ou enviar, a aplicação verifica se o canal continua privado, se a conta é proprietária ou administradora com permissão para publicar e se a eliminação automática está desativada. A verificação repete-se imediatamente antes da publicação. Outros membros do canal podem aceder aos ficheiros; para uso pessoal, manter apenas a própria conta como membro. Alterações no Telegram após a verificação continuam fora do controlo da aplicação.

Mudar de canal não move nem apaga ficheiros. Documentos antigos em Mensagens guardadas ou noutro canal permanecem lá; esta versão lista apenas documentos Lume Drive com metadados da versão atual no canal escolhido. Não existe migração automática. Os nomes locais existentes não são substituídos: antes de descarregar um documento com nome já presente, renomear o elemento local existente. O download fica na raiz; a estrutura de pastas não é sincronizada.

## Idiomas e contas

O menu inclui português de Portugal, inglês, espanhol, francês, hindi, árabe (direita para a esquerda), chinês simplificado, bengali, russo e indonésio. A escolha persiste entre arranques. Nomes de ficheiros, contas e canais são preservados. O crédito **Criado por Antonio Fradique** e **Mais Produtos em** estão traduzidos; o botão abre **https://AntonioFradique.net** no browser predefinido. Diálogos nativos do Windows podem seguir o idioma do sistema; as traduções não tiveram revisão de falantes nativos.

**Adicionar conta** permite guardar várias sessões; **Renomear conta** altera apenas o nome apresentado na aplicação. Cada conta conserva a sua sessão, identidade e canal escolhido. Apenas uma conta fica ligada de cada vez; mudar de conta fecha a ligação anterior e exige premir **Ligar conta selecionada**. Não há ligação nem transferência automática.

**Desligar** conserva a sessão guardada. **Remover conta deste computador** remove essa sessão local e atualiza o backup cifrado, preservando as outras contas. Nenhuma destas ações apaga ficheiros no Telegram ou na biblioteca. Não revoga a autorização no Telegram: para isso, usar **Definições → Dispositivos** no Telegram.

**A integração foi implementada e testada offline. Não foi efetuado login nem qualquer transferência real.** Os testes não provam que a autenticação e as transferências funcionem com a tua conta. O primeiro teste real deve usar um pequeno ficheiro de exemplo e confirmação explícita na aplicação.

## Preparação única pelo responsável da aplicação

O formulário de login não pede API ID nem API hash. Contudo, o Telegram exige esses identificadores internos para qualquer cliente deste tipo: identificam a aplicação, enquanto telefone/código autenticam a conta. [Documentação oficial](https://core.telegram.org/api/obtaining_api_id).

**Esta cópia ainda não tem uma identificação de aplicação configurada.** O botão de início de sessão fica indisponível até essa preparação. Nenhuma credencial foi inventada, extraída do TeleDrive ou reutilizada de terceiros.

Para preparar esta instalação, o responsável regista o Lume Drive em [my.telegram.org](https://my.telegram.org), na secção **API development tools**, e executa `ConfigureTelegram.exe` nesta pasta. A ferramenta recebe API ID e API hash uma única vez, com entrada oculta para o hash; guarda `telegram/application.dpapi` protegido pelo Windows e conserva backup quando há substituição. Não faz login nem contacta o Telegram. Fechar e voltar a abrir a janela Telegram depois da preparação. Não colocar esses valores no chat.

A partir daí, os inícios de sessão nesta instalação pedem só telefone, código e eventual palavra-passe. Uma sessão da versão anterior também permite reutilizar internamente a identificação já guardada, sem voltar a preencher campos de API. A reconexão de uma sessão mantém sempre a sua identificação original.

Esta configuração está vinculada ao utilizador Windows; uma distribuição para outros utilizadores/computadores precisa de preparação própria. **Remover conta deste computador** remove a sessão local dessa conta, preservando a configuração da aplicação. O ZIP não inclui configurações nem sessões reais.

## O que inclui

- Biblioteca local: importação recursiva, pastas vazias, Unicode, criação/renomeação/movimentação, pesquisa, filtros, grelha/lista, recentes, favoritos, arquivo e lixo recuperável.
- Pré-visualização de imagens e texto; HTML mostrado como texto. Exportação sem substituição de destinos existentes.
- Telegram: autenticação por telefone/código, verificação em dois passos, reconexão manual, envio individual e download verificado por tamanho e SHA-256.
- Sessões, nomes de contas e canais escolhidos protegidos por Windows DPAPI para o utilizador atual quando se escolhe guardar a sessão. Telefone, código e palavra-passe não são persistidos pela aplicação.
- Histórico local de envios: se a ligação cair depois de iniciar a publicação, o resultado fica incerto e não há reenvio automático. Atualizar a lista permite confirmar correspondências exatas. Uma página sem correspondência não prova falha.
- Downloads pendentes mantêm registo; a biblioteca guarda um recibo na mesma transação do ficheiro para reconhecer importações já concluídas após reinício. **Concluir cópia local selecionada** permite recuperar uma cópia verificada sem novo download.

## Dados e limites

Os dados ficam em `data`, junto do executável. Fechar a aplicação antes de copiar a pasta completa para backup. A biblioteca local não é cifrada. A proteção DPAPI da sessão depende do utilizador Windows; copiar o ficheiro de sessão para outro computador não garante que possa ser aberto.

**Remover conta deste computador** remove a sessão local e exclui-a do backup cifrado; não revoga a autorização no Telegram. Para revogar, usar **Definições → Dispositivos** no Telegram. Desligar fecha a ligação sem revogar a sessão. A aplicação não acrescenta cifragem aos documentos enviados para a cloud Telegram.

Limites desta implementação, não do serviço Telegram:

- Até **512 MiB por ficheiro** nesta implementação (ainda não os 2 GB das contas gratuitas ou os 4 GB Premium do serviço Telegram), uma transferência de cada vez, espera máxima de 15 minutos por transferência. Não foi medido desempenho com ficheiros grandes.
- Listagem até 50 mensagens examinadas por página e 1000 documentos visíveis. Só documentos com metadados Lume Drive válidos são apresentados; páginas filtradas vazias podem ter mensagens mais antigas.
- Histórico até 1000 envios e 1000 downloads pendentes; preservar os registos ao atingir o limite. Nomes remotos até 400 bytes UTF-8; nomes incompatíveis com Windows podem ser listados mas não importados.
- Até 100 sessões guardadas, uma conta ligada de cada vez. Descoberta examina até 500 conversas e apresenta até 100 canais candidatos; a lista pode ser parcial. A elegibilidade final é verificada ao escolher o canal.
- Sem criação de contas ou canais Telegram, desafios por email, transferências simultâneas entre contas, sincronização de pastas, eliminação remota, player multimédia, preview PDF ou backup automático.
- Biblioteca até 10 000 elementos, 64 níveis e 100 origens por importação; catálogo até 16 MiB. Preview até 20 MiB; texto até 200 000 caracteres.
- Nomes de elementos no lixo continuam reservados. Restaurar e renomear resolve colisões. Pastas arquivadas devem sair do arquivo antes de navegar no conteúdo.
- A interrupção termina apenas o componente Telegram desta aplicação. Um encerramento forçado pode deixar ficheiros em `telegram-staging`; não há remoção automática de resíduos cuja operação ficou desconhecida. Ficheiros sem metadados confirmados ficam preservados para análise.
- Uma falha de disco ao registar um download conserva o registo em memória e adia o fecho normal até o conseguir guardar. Matar o processo ou perder energia nessa janela pode deixar resíduos sem registo. Não foi simulado um corte real de energia.
- Um envio incerto que não apareça na listagem continua bloqueado; não se presume que falhou. Não editar/apagar o histórico para forçar reenvios sem análise.

Atalhos locais: Ctrl+F pesquisa, F2 renomeia, Enter abre, Backspace sobe, Delete move para o lixo. Seleção individual. Importações locais não têm cancelamento; fechar aguarda a cópia.

## Dependências e compilação

C# / WPF com .NET Framework Windows x64, Node.js existente e `teleproto@1.230.1` fixado em `telegram/package-lock.json`. As dependências estão incluídas neste pacote; Node.js não é incluído. Esta máquina usa Node 24.14.1 já instalado. Nada foi instalado globalmente. O executável local não tem assinatura digital.

A integração usa um processo privado com stdin/stdout; não abre servidor HTTP nem coloca credenciais nos argumentos. O ficheiro `telegram/runtime.json` indica o Node desta máquina. Para recompilar noutro Windows com as ferramentas já instaladas:

```powershell
# Só necessário se as dependências locais estiverem ausentes:
npm.cmd ci --ignore-scripts --no-audit --no-fund --prefix telegram
.\build.ps1
.\tests\StoreTests.exe
.\tests\TelegramHostTests.exe
npm.cmd test --prefix telegram
.\LumeDrive.exe --smoke "$PWD\evidence"
```

O script usa o compilador .NET Framework existente e configura o Node encontrado; não instala ferramentas. O código principal está em `src/`, o adaptador em `telegram/adapter.cjs` e o contrato em `telegram/PROTOCOL.md`. As licenças dos componentes distribuídos permanecem nas respetivas pastas em `telegram/node_modules`.

## Validação executada nesta máquina — versão 0.3

- Compilação Windows concluída, com avisos tratados como erros.
- **65** verificações de armazenamento offline.
- **74** verificações de host/contas/canais/DPAPI/subprocessos e **3174** verificações da matriz de traduções (3248 asserções no total). A matriz repete a validação de textos e parâmetros pelos dez idiomas; não são milhares de cenários de integração.
- **22** testes do adaptador: clientes simulados pelo código de produção, tipos reais instalados e subprocesso real offline. Incluem rejeição de canais públicos, falta de permissões, eliminação automática, alteração de permissões durante envio, recibos de outro canal e preservação de ficheiros ao desligar.
- **57** verificações de eventos WPF: navegação, dez idiomas, crédito, identidade dos ficheiros, direção árabe, seleção de contas artificiais e ausência de ligação automática. A ligação ao site foi verificada com um serviço de browser substituído no teste; não foi aberto um browser real durante o teste.
- Renderizações guardadas nos dez idiomas. Inspeção visual: português, inglês, árabe, hindi, bengali, chinês e painel do canal privado com estado explicitamente artificial. As imagens são renderizações dos controlos WPF reais.

Não foram testados login real, transferências reais, todos os Windows, grandes volumes, diálogos nativos de seleção ou gestos reais de arrastar. O resultado de auditoria de dependências preservado em evidence é da entrega anterior; não foi reexecutado nesta revisão. O desempenho de ficheiros grandes e a revisão linguística por falantes nativos continuam por validar.

Resultados e imagens: `evidence/`. Proveniência REA e limites: `evidence/ANALYSIS.md`. O TeleDrive original e o projeto FredDrive não foram alterados. Nenhum código, ícone ou imagem do TeleDrive foi copiado. O ZIP exclui dados locais, sessões, configurações protegidas e backups; preservar os dados existentes ao atualizar uma instalação.

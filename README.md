# BaixALL

<p align="center">
  <strong>Aplicativo desktop para Windows para baixar vídeos e áudios de YouTube, Instagram, X/Twitter e TikTok, com seleção de qualidade, suporte a playlists e carrosséis, fila global com downloads concorrentes e gerenciamento automático de ferramentas.</strong>
</p>

<p align="center">
  <a href="https://github.com/ArkanjoV2/BaixALL/releases/latest"><img src="https://img.shields.io/badge/Vers%C3%A3o_Publicada-1.4.0_Est%C3%A1vel-blue.svg" alt="Versão Estável Publicada"></a>
  <img src="https://img.shields.io/badge/Pr%C3%B3xima_Vers%C3%A3o-1.5.0_(Em_Prepara%C3%A7%C3%A3o)-00b4d8.svg" alt="Versão 1.5.0 em Preparação">
  <a href="https://github.com/ArkanjoV2/BaixALL/blob/main/LICENSE"><img src="https://img.shields.io/badge/Licen%C3%A7a-MIT-green.svg" alt="Licença"></a>
  <img src="https://img.shields.io/badge/Plataforma-Windows_10_%2F_11_(x64)-blue" alt="Plataforma">
  <img src="https://img.shields.io/badge/Tecnologia-.NET_10_%7C_WPF-purple" alt="Tecnologia">
</p>

<p align="center">
  <a href="https://github.com/ArkanjoV2/BaixALL/releases/latest">
    <img src="https://img.shields.io/badge/Baixar_Vers%C3%A3o_Est%C3%A1vel_Oficial_(Releases)-2ea44f?style=for-the-badge&logo=windows&logoColor=white" alt="Baixar Versão Estável Oficial">
  </a>
  <br>
  <a href="https://github.com/ArkanjoV2/BaixALL/releases/download/v1.4.0/BaixALL-Setup-1.4.0.exe">
    <em>Instalador Estável Atual (v1.4.0 Setup.exe)</em>
  </a>
  &nbsp; &bull; &nbsp;
  <a href="https://github.com/ArkanjoV2/BaixALL/releases/download/v1.4.0/BaixALL-1.4.0-win-x64.zip">
    <em>Versão Portátil Atual (v1.4.0 .ZIP)</em>
  </a>
  &nbsp; &bull; &nbsp;
  <a href="https://github.com/ArkanjoV2/BaixALL/releases/download/v1.4.0/checksums-1.4.0.txt">
    <em>Hashes SHA-256 (v1.4.0)</em>
  </a>
</p>

---

## 📋 Sumário

- [Visão Geral](#-visão-geral)
- [Apresentação da Interface](#-apresentação-da-interface)
- [Recursos Principais](#-recursos-principais)
- [Requisitos do Sistema](#-requisitos-do-sistema)
- [Instalação e Download Oficial](#-instalação-e-download-oficial)
- [Como Utilizar](#-como-utilizar)
  - [1. Analisar e Baixar um Vídeo do YouTube](#1-analisar-e-baixar-um-vídeo-do-youtube)
  - [2. Baixar um Reel ou Vídeo do Instagram](#2-baixar-um-reel-ou-vídeo-do-instagram)
  - [3. Baixar Carrosséis com Múltiplos Vídeos (Instagram)](#3-baixar-carrosséis-com-múltiplos-vídeos-instagram)
  - [4. Baixar um Vídeo ou GIF do X/Twitter](#4-baixar-um-vídeo-ou-gif-do-xtwitter)
  - [5. Analisar e Baixar um Vídeo do TikTok](#5-analisar-e-baixar-um-vídeo-do-tiktok)
  - [6. Fila Global e Controle de Concorrência](#6-fila-global-e-controle-de-concorrência)
  - [7. Playlists do YouTube e Downloads em Lote](#7-playlists-do-youtube-e-downloads-em-lote)
  - [8. Histórico e Gerenciamento de Arquivos](#8-histórico-e-gerenciamento-de-arquivos)
  - [9. Atualização das Ferramentas Auxiliares](#9-atualização-das-ferramentas-auxiliares)
  - [10. Assistente de Sessão do YouTube e Recuperação Anti-Bot (Opcional)](#10-assistente-de-sessão-do-youtube-e-recuperação-anti-bot-opcional)
- [Limitações Conhecidas](#-limitações-conhecidas)
- [Como Relatar Problemas e Obter Suporte](#-como-relatar-problemas-e-obter-suporte)
- [Licença e Créditos](#-licença-e-créditos)

---

## 🌐 Visão Geral

O **BaixALL** é um aplicativo desktop nativo desenvolvido em **C#** e **.NET 10** com interface gráfica moderna em **WPF** (padrão MVVM). Criado para oferecer um fluxo prático, transparente e unificado de arquivamento pessoal, ele integra os motores de código aberto **yt-dlp**, **FFmpeg** e **Deno** em um executável autônomo.

A versão **1.5.0** (em preparação para lançamento) introduz o **Assistente Guiado de Sessão do YouTube (protegido por Windows DPAPI)** e ações de recuperação em 1 clique para bloqueios anti-bot do YouTube, aprimorando a base multiplataforma consolidada para **YouTube**, **Instagram**, **X/Twitter** e **TikTok**.

> **Nota sobre as versões:** A versão publicada atualmente na página de [Releases do GitHub](https://github.com/ArkanjoV2/BaixALL/releases/latest) é a **1.4.0** (com suporte a YouTube, Instagram, X/Twitter e TikTok). O Assistente de Sessão do YouTube e as ações rápidas anti-bot integram a versão **1.5.0**, cujos pacotes estão em fase final de validação antes da publicação oficial.

---

## 🖥️ Apresentação da Interface

Interface projetada com foco em clareza, ergonomia visual e feedback operacional em tempo real:

### Análise Multiplataforma (YouTube, Instagram, X/Twitter e TikTok)

| Instagram Reel | X / Twitter Vídeo |
| :---: | :---: |
| [![Análise de Reel do Instagram](docs/screenshots/09-instagram-reel.png)](docs/screenshots/09-instagram-reel.png)<br><sub>Identificação automática com badge rosa `Instagram`, miniatura real e opções de container</sub> | [![Análise de Vídeo do X/Twitter](docs/screenshots/10-twitter-video.png)](docs/screenshots/10-twitter-video.png)<br><sub>Detecção automática com badge ciano `X / Twitter`, resolução máxima e download em MP4</sub> |
| **Carrosséis com Múltiplos Vídeos (Instagram)** | **Fila Multiplataforma Integrada** |
| [![Seleção de Carrossel](docs/screenshots/11-carrossel-selecao.png)](docs/screenshots/11-carrossel-selecao.png)<br><sub>Seleção individual por vídeo, contadores de mídia e aviso informativo para fotos estáticas</sub> | [![Fila Multiplataforma](docs/screenshots/12-fila-multiplataforma.png)](docs/screenshots/12-fila-multiplataforma.png)<br><sub>Downloads de múltiplas plataformas convivendo na mesma fila com ações individuais</sub> |

<br>

### YouTube, Playlists e Ferramentas

| Playlists e Lotes do YouTube | Histórico Multiplataforma |
| :---: | :---: |
| [![Seleção de Playlist do YouTube](docs/screenshots/06-playlist-selecao.png)](docs/screenshots/06-playlist-selecao.png)<br><sub>Seleção granular de itens, botões em lote e subpasta automática</sub> | [![Histórico Multiplataforma](docs/screenshots/13-historico-multiplataforma.png)](docs/screenshots/13-historico-multiplataforma.png)<br><sub>Registro com badges por plataforma, data, formato e atalhos rápidos</sub> |
| **Seleção de Resoluções e Áudio** | **Gerenciador de Ferramentas** |
| [![Seleção de Qualidade](docs/screenshots/02-selecao-qualidade.png)](docs/screenshots/02-selecao-qualidade.png)<br><sub>Menu inteligente de resoluções (144p até 4K) e containers MP4/MKV</sub> | [![Ferramentas do Sistema](docs/screenshots/05-ferramentas.png)](docs/screenshots/05-ferramentas.png)<br><sub>Status operacional e versão de yt-dlp, FFmpeg, ffprobe e Deno</sub> |

> 📸 *Todas as capturas acima foram obtidas diretamente de execuções oficiais em ambiente Windows 11 x64. Consulte [docs/screenshots/README.md](docs/screenshots/README.md) para detalhes técnicos.*

---

## 📚 Recursos Principais

- **Suporte Multiplataforma:** Baixe vídeos públicos do **YouTube**, **Instagram** (Reels, posts e carrosséis), **X/Twitter** (vídeos e GIFs animados) e **TikTok** (vídeos públicos por links canônicos e links curtos compartilhados).
- **Identificação Automática de Plataforma:** Ao colar qualquer URL suportada, o BaixALL identifica a plataforma e aplica badges coloridos (`YouTube`, `Instagram`, `X / Twitter`, `TikTok`) na análise, na fila e no histórico.
- **Verificação Transparente de Marca-d'Água no TikTok:** Classifica individualmente cada fluxo do TikTok em três estados (`NoWatermark`, `Unknown` e `Watermarked`), priorizando fontes limpas de reprodução verificadas e impedindo qualquer fallback silencioso para formatos não verificados ou com marca-d'água.
- **Assistente de Sessão do YouTube (Opcional, Criptografia DPAPI):** Desligado por padrão; quando o YouTube exigir verificação anti-bot, permite colar sua sessão em 1 clique (com filtragem automática apenas para `youtube.com`/`google.com`, criptografia local DPAPI e arquivos temporários efêmeros) ou ativar via perfil local do Firefox, sem nunca enviar cookies para outras plataformas.
- **Carrosséis e Coleções Granulares:** Em publicações com múltiplas mídias (Instagram) ou playlists (YouTube), escolha exatamente quais vídeos deseja baixar por meio de caixas de seleção, com botões para **Selecionar Todos**, **Desmarcar Todos** e **Inverter Seleção**.
- **Mesclagem Automática com FFmpeg:** Combina automaticamente as melhores faixas de vídeo e áudio em containers universais (**MP4** ou **MKV**).
- **Modo Somente Áudio:** Extraia o áudio original (M4A/AAC ou Opus) ou realize a conversão direta para **MP3** (320 kbps estéreo).
- **Fila Global com Concorrência Configurável:** Controle a taxa de downloads concorrentes (1, 2 ou 3 simultâneos na aba Configurações).
- **Cancelamento Preciso:** Botão **Cancelar** por item individual e **Cancelar Lote** por coleção, garantindo a exclusão imediata de arquivos temporários parciais (`.part`, `.ytdl`).
- **Diálogo de Fechamento Preventivo:** Ao tentar fechar a aplicação com downloads ativos ou pendentes, um aviso de confirmação oferece as opções **Não** (mantém o download em execução) e **Sim** (cancela e fecha de forma limpa, sem processos órfãos).
- **Histórico Local e Rastreabilidade:** Histórico salvo localmente em `%LOCALAPPDATA%\BaixALL\history.json` com chaves canônicas exclusivas (`yt:ID`, `ig:ID`, `x:ID`, `tt:ID`) e atalhos para abrir o arquivo ou localizá-lo no Explorer.
- **Gerenciador Integrado de Ferramentas:** Detecta, instala e atualiza `yt-dlp`, `FFmpeg`, `ffprobe` e `Deno` em pasta isolada do usuário (`%LOCALAPPDATA%\BaixALL\tools`), sem alterar o `PATH` do sistema.
- **Interface Fluent Design:** Temas Escuro (Dark) e Claro (Light) nativos, com suporte completo ao idioma Português do Brasil.
- **Distribuição Autônoma (Self-Contained):** O runtime .NET 10 LTS já está embutido. Não requer .NET SDK, Python, Node.js ou Visual Studio pré-instalados.

---

## 💻 Requisitos do Sistema

- **Arquitetura:** Processador de 64 bits (x64 / AMD64).
- **Sistema Operacional:**
  - **Windows 11 (64-bit):** Totalmente suportado (sistema com suporte oficial ativo pela Microsoft).
  - **Windows 10 (64-bit):** Recomendado para versões no ciclo de suporte oficial (ex.: 22H2 atualizado ou canais LTSC corporativos).
  - *Compatibilidade técnica:* Requer Windows 10 build 17763 (versão 1809) ou superior.
- **Runtimes Externos:** Nenhum runtime adicional é necessário (binários autônomos embutidos).
- **Espaço Livre em Disco:** Mínimo de 300 MB livres para o aplicativo e ferramentas auxiliares, além do espaço livre necessário para as mídias baixadas.
- **Conexão:** Acesso à internet para análise e download das mídias.

---

## 🚀 Instalação e Download Oficial

Consulte o [Guia de Instalação](docs/GUIA_INSTALACAO.md) para o passo a passo completo.

> ⚠️ **Aviso sobre a versão publicada atualmente:**  
> Os pacotes da versão **1.5.0** (Assistente de Sessão do YouTube e recuperação anti-bot em 1 clique) estão em validação final antes da publicação. Enquanto a Release `v1.5.0` não for publicada na [página oficial de Releases](https://github.com/ArkanjoV2/BaixALL/releases/latest), os links diretos abaixo apontam para a versão estável publicada **1.4.0**.

### Pacotes Publicados Atualmente — Versão Estável 1.4.0

| Pacote | Link Direto (v1.4.0) | Descrição |
| :--- | :--- | :--- |
| **Instalador Oficial (Setup)** | [Baixar BaixALL-Setup-1.4.0.exe](https://github.com/ArkanjoV2/BaixALL/releases/download/v1.4.0/BaixALL-Setup-1.4.0.exe) | Assistente completo com atalhos e desinstalador (Recomendado) |
| **Versão Portátil (.ZIP)** | [Baixar BaixALL-1.4.0-win-x64.zip](https://github.com/ArkanjoV2/BaixALL/releases/download/v1.4.0/BaixALL-1.4.0-win-x64.zip) | Execução direta sem necessidade de instalação |
| **Manifesto de Hashes** | [Baixar checksums-1.4.0.txt](https://github.com/ArkanjoV2/BaixALL/releases/download/v1.4.0/checksums-1.4.0.txt) | Hashes criptográficos oficiais SHA-256 |

### Tabela de Integridade Criptográfica (v1.4.0 — SHA-256)

| Arquivo | Tamanho Exato | Hash SHA-256 Oficial |
| :--- | :---: | :--- |
| `BaixALL-Setup-1.4.0.exe` | 45.904.840 bytes | `3ee7be401ba46d0a47793cf738b99c2fd1dc864658a48ebf9478c55d1752ac36` |
| `BaixALL-1.4.0-win-x64.zip` | 63.459.198 bytes | `6be0502566550efb45948699ba76a44d59dc9e18471df3980128d8102072169a` |
| `checksums-1.4.0.txt` | 182 bytes | `0f12d288b53778972b9c0ee41f5215cebb36a1349e0075c7f216238fbb3cdeb3` |

> 🛡️ **Orientações de Segurança sobre o Windows SmartScreen:**  
> Programas independentes de código aberto recém-lançados podem apresentar um aviso de reputação do Windows Defender SmartScreen (*"O Windows protegeu o seu computador"*).  
> - **Recomendação:** Sempre confirme que você baixou o arquivo da [Release oficial v1.4.0](https://github.com/ArkanjoV2/BaixALL/releases/tag/v1.4.0) e compare o hash SHA-256 com os valores acima via PowerShell (`Get-FileHash <arquivo> -Algorithm SHA256`).  
> - Não desative defesas do sistema operacional. Consulte as orientações no [Guia de Instalação](docs/GUIA_INSTALACAO.md#4-avisos-de-reputação-do-windows-defender-smartscreen).

---

## 📖 Como Utilizar

### 1. Analisar e Baixar um Vídeo do YouTube
1. Copie o endereço do vídeo no navegador.
2. Na tela inicial do BaixALL, cole o link no campo de entrada e clique em **"Analisar"** (ou pressione `Enter`).
3. Escolha a resolução desejada (ou selecione a opção padrão **"Melhor qualidade disponível"**).
4. Clique em **"Baixar Agora"** (ou **"Baixar Áudio"**) para enviar à fila.

### 2. Baixar um Reel ou Vídeo do Instagram
1. Copie o link do Reel (`instagram.com/reel/...`) ou do post com vídeo (`instagram.com/p/...`).
2. Cole no campo de entrada e clique em **"Analisar"**. O BaixALL identifica a plataforma exibindo o badge rosa `Instagram`.
3. Escolha a qualidade e o container desejados e clique em **"Baixar Agora"**.

### 3. Baixar Carrosséis com Múltiplos Vídeos (Instagram)
1. Cole a URL do post carrossel do Instagram contendo múltiplos vídeos (inclusive carrosséis mistos combinando fotos e vídeos).
2. O BaixALL exibe o badge `CARROSSEL DO INSTAGRAM`, a quantidade total de mídias e a lista dos vídeos encontrados, preservando seus índices originais de publicação.
3. Marque ou desmarque os vídeos desejados individualmente ou use os botões **"Selecionar Todos"** / **"Desmarcar Todos"**.
   - *Nota:* Imagens estáticas são desabilitadas com aviso visual explicativo, permitindo selecionar e baixar os vídeos presentes na publicação.
4. Clique em **"Adicionar Vídeos Selecionados à Fila"**. Os arquivos serão organizados em uma subpasta automática com a legenda do post.

### 4. Baixar um Vídeo ou GIF do X/Twitter
1. Copie o link do tweet/post (`x.com/...` ou `twitter.com/...`).
2. Cole no campo de entrada e clique em **"Analisar"**. O aplicativo identifica a plataforma com o badge ciano `X / Twitter`.
3. Posts com GIFs animados são automaticamente processados como arquivos de vídeo MP4.
4. Clique em **"Baixar Agora"**.
   - *Nota:* Publicações que contenham apenas texto ou imagens estáticas exibem uma mensagem informativa em português.

### 5. Analisar e Baixar um Vídeo do TikTok
1. Copie a URL pública do vídeo do TikTok — são aceitos links canônicos (`tiktok.com/@usuario/video/ID`, `m.tiktok.com/v/ID.html`) e links curtos de compartilhamento (`vm.tiktok.com/...`, `vt.tiktok.com/...`, `tiktok.com/t/...`).
2. Cole o link no campo de entrada do BaixALL e clique em **"Analisar"**. O aplicativo identifica a plataforma com o badge turquesa `TikTok`, resolve links curtos para o identificador canônico (`tt:ID`) e exibe o criador (`@usuario`), duração, resolução máxima e o estado de verificação da marca-d'água.
3. **Como o BaixALL trata a marca-d'água do TikTok (3 estados distintos):**
   - **`NoWatermark` (`✓ Sem marca-d'água`):** Ocorre somente quando há evidência positiva nos metadados de que o formato é uma fonte direta de reprodução limpa disponibilizada pela plataforma (`play_addr`, fluxos de playback `bytevc1_*` / `h264_*` verificados). Nessa condição, o BaixALL seleciona automaticamente a melhor qualidade limpa disponível e constrói o seletor usando exclusivamente os `format_id` exatos verificados, descartando fluxos `bytevc2` incompatíveis e combinando áudio quando necessário.
   - **`Unknown` (`• Marca-d'água não verificada`):** Ocorre quando os metadados retornados pelo extrator não permitem confirmar nem a ausência nem a presença de sobreposição. O BaixALL **não promete vídeo limpo** e **não seleciona o formato automaticamente**: exibe um aviso claro e exige que o usuário escolha manualmente a qualidade desejada na lista caso queira prosseguir.
   - **`Watermarked` (`⚠ Apenas com marca-d'água`):** Ocorre quando nenhuma fonte limpa está disponível e restam apenas fluxos explicitamente marcados com marca-d'água (`download` / `download_addr` com nota `watermarked`). O aplicativo **nunca baixa essa versão silenciosamente**: nenhuma opção vem pré-selecionada e o download permanece bloqueado até que o usuário marque explicitamente a caixa de consentimento (*"Autorizo baixar a versão com marca-d'água"*).
4. Clique em **"Baixar Agora"** (ou selecione **"Baixar somente o áudio do vídeo"** para extrair MP3, M4A ou Opus).
   - *Importante:* O BaixALL **não realiza remoção artificial, corte, desfoque ou pós-processamento de imagem** sobre vídeos e **não garante que 100% dos vídeos do TikTok terão fonte sem marca-d'água disponível**. Caso uma fonte limpa selecionada deixe de estar disponível no instante do download, a tarefa falha de forma segura e transparente, sem recorrer silenciosamente a formatos não verificados ou com marca-d'água.

### 6. Fila Global e Controle de Concorrência
- A aba **Fila de Downloads** centraliza itens de todas as plataformas com seus respectivos badges.
- Acompanhe em tempo real a velocidade, o percentual, o tempo estimado (ETA) e o tamanho baixado.
- Na aba **Configurações**, ajuste o limite de downloads simultâneos (1, 2 ou 3).
- Utilize o botão **"Cancelar"** para interromper um item específico ou **"Cancelar Lote"** para interromper uma coleção inteira.

### 7. Playlists do YouTube e Downloads em Lote
1. Cole a URL de uma playlist do YouTube (`playlist?list=...`) ou um link híbrido.
2. Em links híbridos, escolha entre baixar apenas o vídeo avulso ou carregar a playlist inteira.
3. Selecione os itens desejados e clique em **"Adicionar à Fila"**. O progresso será acompanhado pelo painel de lote superior.

### 8. Histórico e Gerenciamento de Arquivos
- Acesse a aba **Histórico** para visualizar todas as conclusões com badges coloridos por plataforma (`YouTube`, `Instagram`, `X / Twitter`, `TikTok`).
- Utilize os botões **"Abrir"** para reproduzir a mídia no aplicativo padrão do Windows ou **"Pasta"** para abri-la no Explorer.
- O botão **"Limpar Histórico"** remove os registros visuais sem apagar os arquivos físicos do computador.

### 9. Atualização das Ferramentas Auxiliares
As plataformas frequentemente ajustam seus mecanismos de entrega de vídeo.
- Na aba **Ferramentas**, visualize o status e a versão de cada componente.
- Clique em **"Verificar Atualizações"** para atualizar `yt-dlp`, `FFmpeg` ou `Deno` de forma atômica e segura, ou habilite a atualização automática do `yt-dlp` na inicialização em **Configurações**.

### 10. Assistente de Sessão do YouTube e Recuperação Anti-Bot (Opcional)
Por padrão, o BaixALL opera **100% sem login e sem envio de cookies**. Caso o YouTube exija a verificação *"Sign in to confirm you're not a bot"* para sua conexão:
1. No próprio card da fila (ou em **Configurações > Sessão do YouTube**), clique em **"Conectar Sessão do YouTube"** (ou atualize o `yt-dlp` em 1 clique).
2. **Opção 1 (Chrome, Edge, Brave, Opera ou Firefox):** Em uma janela anônima, faça login no YouTube (de preferência com conta secundária), acesse `youtube.com/robots.txt`, copie os cookies com uma extensão local (ex.: *Get cookies.txt LOCALLY*), feche a janela anônima e clique em **"Colar Sessão Copiada (1 clique)"** (ou importe um arquivo `cookies.txt`).
3. **Opção 2 (Firefox em 1 clique):** Caso utilize o Mozilla Firefox no Windows, clique em **"Ativar via Firefox"** sem precisar de extensão.
4. Clique em **"↻ Tentar Novamente"** no item da fila para concluir o download imediatamente. A qualquer momento, clique em **"Desconectar e Apagar Sessão"** para remover os dados criptografados do disco.

---

## ⚠️ Limitações Conhecidas

1. **Dependência de Extratores Upstream e Disponibilidade das Plataformas:**  
   O BaixALL baseia sua extração no projeto de código aberto `yt-dlp`. Alterações na infraestrutura das plataformas (YouTube, Instagram, X/Twitter e TikTok), restrições geográficas de IP ou medidas anti-scraping podem impactar temporariamente a análise até que novas versões dos componentes sejam atualizadas na aba *Ferramentas*. **Não há garantia de compatibilidade universal com toda e qualquer publicação.**
2. **Limitações Específicas da Integração TikTok:**  
   - **Disponibilidade de Fonte Sem Marca-d'Água:** Nem toda publicação do TikTok disponibiliza um fluxo direto de reprodução sem marca-d'água nos metadados públicos. Quando não houver confirmação positiva (`Unknown`) ou quando houver apenas versão com marca-d'água (`Watermarked`), o BaixALL informa o estado real na interface e jamais promete ausência de marca-d'água sem evidência.
   - **Escopos Não Suportados no TikTok:** Publicações de fotos/slideshows (`/photo/`), transmissões ao vivo (`/live`), Stories (`/story/`), páginas de perfil inteiro (`/@usuario`), tags e páginas de áudio/música não fazem parte do escopo e são recusadas com mensagem explicativa em português.
   - **Bloqueios de IP e Links Expirados:** O TikTok pode bloquear temporariamente requisições de determinados endereços IP (`status code 10204`) ou invalidar links curtos expirados; nesses casos, o aplicativo apresenta uma mensagem amigável orientando o usuário.
3. **Autenticação e Conteúdos Privados:**  
   Stories, contas privadas, conteúdos com restrição de idade, Spaces e perfis inteiros estão fora do escopo. Qualquer mídia que exija login retorna uma mensagem informativa; o aplicativo não solicita, não armazena e não utiliza credenciais ou cookies locais de navegadores.
4. **Fotos em Carrosséis e Publicações Estáticas:**  
   O BaixALL é projetado para download de mídia audiovisual. Fotos estáticas em carrosséis do Instagram são desabilitadas com aviso visual, e posts sem vídeo no X/Twitter ou slideshows de fotos no TikTok são rejeitados de forma informativa.
5. **Persistência da Fila entre Reinicializações:**  
   Itens pendentes ou downloads em andamento na fila não são persistidos caso o aplicativo seja fechado. Ao tentar encerrar com itens ativos, o diálogo de confirmação previne cancelamentos acidentais. O histórico de itens já concluídos e as configurações permanecem preservados no disco.
6. **Estabilidade de Conexão:**  
   Instabilidades de rede prolongadas durante downloads pesados podem exigir que o item correspondente seja enfileirado novamente.

---

## 💬 Como Relatar Problemas e Obter Suporte

- **Encontrou um erro ou falha?** Abra um [Relato de Bug](https://github.com/ArkanjoV2/BaixALL/issues/new?template=bug_report.yml).
- **Tem uma sugestão de melhoria?** Abra uma [Sugestão de Funcionalidade](https://github.com/ArkanjoV2/BaixALL/issues/new?template=feature_request.yml).
- **Orientações gerais de suporte:** Consulte nosso [Guia de Suporte](SUPPORT.md).
- **Relatório Privado de Vulnerabilidades:** Consulte a nossa política em [SECURITY.md](SECURITY.md).
- **Versões Anteriores:** As versões anteriores continuam arquivadas e disponíveis para consulta na página de [Releases](https://github.com/ArkanjoV2/BaixALL/releases).

---

## 📜 Licença e Créditos

- **BaixALL:** Distribuído sob a licença **MIT** (consulte o arquivo [LICENSE](LICENSE)).
- **Componentes de Terceiros:** Integra `yt-dlp` (Unlicense), `FFmpeg` / `ffprobe` (GPLv3), `Deno` (MIT) e bibliotecas .NET (MIT/Apache 2.0). Detalhes sobre isolamento de processo e conformidade legal com a GPLv3 estão formalmente documentados em [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

---

<p align="center">
  <sub>BaixALL — Desenvolvido de forma independente para arquivamento pessoal e interoperabilidade técnica.</sub>
</p>

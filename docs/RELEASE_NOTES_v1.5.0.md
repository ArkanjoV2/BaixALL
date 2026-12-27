# BaixALL 1.5.0 — Assistente de Sessão do YouTube (DPAPI) e Recuperação Anti-Bot

Apresentamos a versão estável **1.5.0** do **BaixALL**, focada em resolver falhas de extração causadas pelo bloqueio de verificação do YouTube (*"Sign in to confirm you're not a bot"*) com ações de recuperação em 1 clique, um **Assistente Guiado de Sessão do YouTube** opcional e criptografado via **Windows DPAPI**, e um novo classificador centralizado de erros multiplataforma.

> **Importante:** Por padrão, o BaixALL permanece **100% desconectado** (nenhum cookie é lido ou enviado sem ação explícita do usuário). Quando ativada voluntariamente, a sessão é restrita exclusivamente a links do YouTube — jamais enviada ao Instagram, X/Twitter ou TikTok.

---

## 🚀 Novidades da Versão 1.5.0

### 1. Assistente Guiado de Sessão do YouTube (Opcional, Criptografia DPAPI)
- **Colar Sessão Copiada (1 clique) ou Importar `cookies.txt`:** Compatível com **Chrome, Edge, Brave, Opera e Firefox**, limpando automaticamente a área de transferência do Windows após a colagem e incluindo atalho para `youtube.com/robots.txt`.
- **Modo Firefox em 1 clique (sem extensão):** Ativação direta via perfil local do Firefox quando instalado no Windows.
- **Filtragem Estrita e Criptografia Local:** Aceita apenas linhas Netscape válidas de `youtube.com`, `google.com`, `googlevideo.com` e `youtu.be` (preservando `#HttpOnly_`), descartando cookies de quaisquer outros sites, criptografando em repouso com **Windows DPAPI (`CurrentUser`)** e gerando arquivos temporários efêmeros sobrescritos com zeros e removidos imediatamente após cada uso.
- **Desconexão Imediata:** Botão **Desconectar e Apagar Sessão** em 1 clique.

### 2. Recuperação Anti-Bot em 1 Clique (Camada 1)
- **Verificação Silenciosa de `yt-dlp` na Inicialização:** Detecta novas versões do `yt-dlp` ao abrir o aplicativo e permite habilitar atualização automática na inicialização em *Configurações* (respeitando downloads ativos).
- **Ações Diretas na Fila e no Banner:** Itens bloqueados pelo anti-bot do YouTube exibem os botões **Conectar Sessão do YouTube**, **Atualizar yt-dlp**, **Abrir Vídeo no Navegador** e **↻ Tentar Novamente** (reenfileirando a tarefa imediatamente em 1 clique).

### 3. Classificador Contextual de Erros Multiplataforma (`YtDlpErrorClassifier`)
- **Fim do Falso Positivo de Stories do Instagram:** O argumento `--cookies-from-browser` não é mais confundido com Stories do Instagram fora do contexto explícito de Story (`/stories/` ou `[instagram:story]`).
- **Normalização Completa no Windows:** Reconhece todas as variantes de `"Sign in to confirm you're not a bot"` (com apóstrofo ASCII, tipográfico `U+2018`/`U+2019`, sem apóstrofo ou com `U+FFFD` de bytes CP1252 `0x92`), combinando `stdout` e `stderr` com `--encoding utf-8` em vídeos, áudios e playlists.

---

## 🧪 Qualidade e Testes Automatizados

- **Suíte de Testes:** **346 testes automatizados aprovados** (0 falhas, 0 ignorados), incluindo validação direta do formato Netscape efêmero no `yt-dlp.exe` e captura real de bytes CP1252 no `ProcessRunner`.
- **Homologação Real:** Validado em máquina virtual Windows 11 isolada (`1366x768`), confirmando criptografia DPAPI, limpeza de área de transferência, eliminação de arquivos temporários efêmeros e conclusão do download em 1 clique.

---

## 📦 Arquivos Oficiais da Versão e Hashes SHA-256

| Arquivo | Descrição | Tamanho Exato | Hash SHA-256 |
| :--- | :--- | :--- | :--- |
| `BaixALL-Setup-1.5.0.exe` | Instalador oficial assistido para Windows x64 (Inno Setup 6) | 45.929.820 bytes | `54e45a46cc650090d41e1d0edf72f9319a68511a1c6b87d0a5583295aa005cb3` |
| `BaixALL-1.5.0-win-x64.zip` | Pacote portátil autônomo (execução direta, win-x64) | 63.493.505 bytes | `78b60e85a73947c9742698e20c60db7be74f8eb44bc4e750580b1f6ba9c7684f` |
| `checksums-1.5.0.txt` | Manifesto de verificação criptográfica SHA-256 | 182 bytes | `d5c42eaebc12af4228b3f05f2b7d37ab79f39e7df11e31f04194e8cc88f7b957` |

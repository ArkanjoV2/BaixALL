using System;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using BaixALL.App.Models;

namespace BaixALL.App.Services;

/// <summary>
/// Classificador centralizado e sensível ao contexto de plataforma para erros retornados pelo yt-dlp.
/// </summary>
public static class YtDlpErrorClassifier
{
    private static readonly PlatformService PlatformDetector = new();

    private static readonly Regex MultiWhitespaceRegex = new(@"\s+", RegexOptions.Compiled);

    private static readonly Regex SensitiveHeaderRegex = new(
        @"(?i)(cookie|set-cookie|authorization)\s*[:=]\s*[^\r\n]+",
        RegexOptions.Compiled);

    private static readonly Regex SensitiveCookiesArgRegex = new(
        @"(?i)(--cookies\s+)(""[^""]+""|\S+)",
        RegexOptions.Compiled);

    private static readonly Regex EphemeralLeaseFileRegex = new(
        @"(?i)[^\s""']*yt_lease_[0-9a-f]+\.txt",
        RegexOptions.Compiled);

    public const string YouTubeAntiBotMessage =
        "O YouTube solicitou uma verificação de segurança para esta conexão ou sessão.\n\n" +
        "O BaixALL não consegue concluir essa verificação automaticamente.\n\n" +
        "Aguarde e tente novamente mais tarde. Se o problema persistir, verifique se o vídeo pode ser reproduzido normalmente na mesma conexão e considere testar outra rede confiável.\n\n" +
        "Essa restrição é aplicada pelo próprio YouTube e não significa necessariamente que o vídeo seja privado ou que esteja indisponível.";

    public const string YouTubeAntiBotWithSessionMessage =
        "O YouTube continuou solicitando verificação de segurança mesmo com uma sessão configurada.\n\n" +
        "Os cookies configurados podem ter expirado ou sido invalidados pelo navegador. Abra o Assistente de Sessão do YouTube para reconectar (de preferência em janela anônima fechada logo após copiar) ou desconectar a sessão atual.";

    public const string BrowserCookieReadFailureMessage =
        "Não foi possível ler os cookies do perfil do navegador configurado (o banco de cookies pode estar bloqueado ou ausente). Feche o navegador e tente novamente, ou utilize a opção 'Colar Sessão' no Assistente do YouTube.";

    public const string InstagramStoryAuthMessage =
        "O download de Stories do Instagram exige login com conta de usuário, o que não é suportado pelo BaixALL por motivos de segurança.";

    public const string InstagramRestrictedMessage =
        "O Instagram restringiu o acesso público a esta publicação (exige login na plataforma ou conteúdo privado). O BaixALL opera apenas com mídias públicas e não armazena credenciais do usuário.";

    public const string GenericAuthRequiredMessage =
        "A plataforma exigiu autenticação (login ou cookies) para acessar este conteúdo. O BaixALL opera apenas com mídias públicas e não solicita nem armazena credenciais.";

    public const string TikTokCleanSourceUnavailableMessage =
        "A fonte sem marca-d'água selecionada deixou de estar disponível para este vídeo. O download foi encerrado sem utilizar outra fonte não verificada.";

    public const string GenericFormatUnavailableMessage =
        "O formato de vídeo solicitado não está disponível nesta publicação.";

    public static YtDlpErrorClassification Classify(YtDlpErrorContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var combinedRaw = CombineProcessOutput(context.StandardError, context.StandardOutput);
        if (string.IsNullOrWhiteSpace(combinedRaw))
        {
            return new YtDlpErrorClassification(
                YtDlpErrorKind.Unknown,
                "Ocorreu um erro desconhecido durante a operação.",
                ResolveEffectivePlatform(context, string.Empty));
        }

        var lowerRaw = combinedRaw.ToLowerInvariant();
        var normalized = NormalizeForMatching(combinedRaw);
        var platform = ResolveEffectivePlatform(context, lowerRaw);

        // 1. Regras específicas do TikTok
        if (lowerRaw.Contains("your ip address is blocked from accessing this post") ||
            lowerRaw.Contains("status code 10204"))
        {
            return new YtDlpErrorClassification(
                YtDlpErrorKind.TikTokRestricted,
                "O TikTok bloqueou o acesso a esta publicação a partir da sua conexão ou região.",
                PlatformType.TikTok);
        }

        if (lowerRaw.Contains("you do not have permission to view this post") ||
            lowerRaw.Contains("status code 10216") ||
            lowerRaw.Contains("status code 10222") ||
            normalized.Contains("tiktok is requiring login") ||
            normalized.Contains("not be comfortable for some audiences") ||
            (platform == PlatformType.TikTok && normalized.Contains("requiring login")))
        {
            return new YtDlpErrorClassification(
                YtDlpErrorKind.TikTokRestricted,
                "Este vídeo do TikTok é privado, possui restrição de idade ou exige login na plataforma. O BaixALL opera apenas com vídeos públicos.",
                PlatformType.TikTok);
        }

        if (lowerRaw.Contains("status code 10202") ||
            lowerRaw.Contains("status code 10221") ||
            lowerRaw.Contains("status code 10203") ||
            lowerRaw.Contains("status code 10215") ||
            (platform == PlatformType.TikTok &&
             (normalized.Contains("video not available") || normalized.Contains("unable to find video"))))
        {
            return new YtDlpErrorClassification(
                YtDlpErrorKind.VideoUnavailable,
                "Este vídeo do TikTok foi removido ou não está mais disponível.",
                PlatformType.TikTok);
        }

        if (lowerRaw.Contains("unsupported url: https://www.tiktok.com/?_r=1") ||
            lowerRaw.Contains("unsupported url: https://www.tiktok.com/"))
        {
            return new YtDlpErrorClassification(
                YtDlpErrorKind.InvalidUrl,
                "O link curto do TikTok expirou, é inválido ou não redirecionou para um vídeo público.",
                PlatformType.TikTok);
        }

        // 2. Formato solicitado indisponível (preserva proteção estrita do TikTok NoWatermark)
        if (normalized.Contains("requested format is not available"))
        {
            if (context.IsCleanTikTokRequest)
            {
                return new YtDlpErrorClassification(
                    YtDlpErrorKind.TikTokCleanSourceUnavailable,
                    TikTokCleanSourceUnavailableMessage,
                    PlatformType.TikTok);
            }

            return new YtDlpErrorClassification(
                YtDlpErrorKind.FormatUnavailable,
                GenericFormatUnavailableMessage,
                platform);
        }

        // 3. Regras específicas do X/Twitter
        if (normalized.Contains("no video could be found in this tweet"))
        {
            return new YtDlpErrorClassification(
                YtDlpErrorKind.NoVideoFormats,
                "Esta publicação do X/Twitter não contém nenhum vídeo.",
                PlatformType.Twitter);
        }

        if (normalized.Contains("this tweet has been deleted") ||
            normalized.Contains("tweet not found") ||
            normalized.Contains("status does not exist"))
        {
            return new YtDlpErrorClassification(
                YtDlpErrorKind.ContentRemoved,
                "Esta publicação do X/Twitter foi excluída ou não existe mais.",
                PlatformType.Twitter);
        }

        // 4. Sem formatos de vídeo
        if (normalized.Contains("no video formats found") ||
            normalized.Contains("no video could be found"))
        {
            return new YtDlpErrorClassification(
                YtDlpErrorKind.NoVideoFormats,
                "Esta publicação não contém vídeos disponíveis para download.",
                platform);
        }

        // 5. Link temporário expirado
        if (normalized.Contains("url has expired") ||
            normalized.Contains("signature has expired") ||
            normalized.Contains("signature expired") ||
            (normalized.Contains("http error 403") && lowerRaw.Contains("fbcdn")))
        {
            return new YtDlpErrorClassification(
                YtDlpErrorKind.LinkExpired,
                "O link temporário da mídia expirou. Realize uma nova análise da publicação para obter links atualizados.",
                platform);
        }

        // 6. Limite de requisições (HTTP 429)
        if (normalized.Contains("http error 429") ||
            normalized.Contains("too many requests"))
        {
            return new YtDlpErrorClassification(
                YtDlpErrorKind.RateLimited,
                "A plataforma atingiu temporariamente o limite de requisições para o seu endereço IP. Aguarde alguns minutos antes de tentar novamente.",
                platform);
        }

        // 7. Restrição de idade (avaliada antes de LOGIN_REQUIRED/anti-bot genéricos)
        if (normalized.Contains("sign in to confirm your age") ||
            (platform == PlatformType.YouTube && normalized.Contains("age-restricted")))
        {
            return new YtDlpErrorClassification(
                YtDlpErrorKind.AgeRestricted,
                "Este vídeo requer autenticação de idade e não pode ser baixado sem login.",
                platform);
        }

        // 8. Conteúdo privado (avaliado antes de LOGIN_REQUIRED/anti-bot genéricos)
        if (normalized.Contains("private video"))
        {
            return new YtDlpErrorClassification(
                YtDlpErrorKind.PrivateContent,
                "Este vídeo é privado e não pode ser acessado publicamente.",
                platform);
        }

        if (normalized.Contains("account is private") || normalized.Contains("is private"))
        {
            return new YtDlpErrorClassification(
                YtDlpErrorKind.PrivateContent,
                "Esta publicação é privada e não pode ser acessada sem autorização do autor.",
                platform);
        }

        // 8b. Falha de leitura/descriptografia de banco de cookies do navegador
        if (normalized.Contains("could not find firefox cookies database") ||
            normalized.Contains("failed to decrypt with dpapi") ||
            (normalized.Contains("could not copy") && normalized.Contains("cookie")) ||
            (context.HasActiveYouTubeSession && normalized.Contains("database is locked")))
        {
            return new YtDlpErrorClassification(
                YtDlpErrorKind.BrowserCookieReadFailure,
                BrowserCookieReadFailureMessage,
                platform);
        }

        // 9. Verificação anti-bot do YouTube (exige contexto de plataforma YouTube)
        if (platform == PlatformType.YouTube && IsYouTubeAntiBotSignal(normalized))
        {
            var antiBotMsg = context.HasActiveYouTubeSession
                ? YouTubeAntiBotWithSessionMessage
                : YouTubeAntiBotMessage;

            return new YtDlpErrorClassification(
                YtDlpErrorKind.YouTubeAntiBot,
                antiBotMsg,
                PlatformType.YouTube,
                DiagnosticHint: "Restrição anti-bot/LOGIN_REQUIRED detectada pelo YouTube. Consulte o log técnico para o código de saída e a saída original (sem credenciais).");
        }

        // 10. Stories do Instagram (exige plataforma Instagram + evidência explícita de Story + erro compatível)
        if (platform == PlatformType.Instagram &&
            HasInstagramStoryEvidence(context.Url, lowerRaw) &&
            HasAuthenticationOrUnreachableSignal(normalized))
        {
            return new YtDlpErrorClassification(
                YtDlpErrorKind.InstagramStoryAuthentication,
                InstagramStoryAuthMessage,
                PlatformType.Instagram);
        }

        // 11. Instagram (não-Story) com restrição de acesso/autenticação
        if (platform == PlatformType.Instagram &&
            (normalized.Contains("instagram api is not granting access") ||
             normalized.Contains("empty media response") ||
             HasAuthenticationOrUnreachableSignal(normalized)))
        {
            return new YtDlpErrorClassification(
                YtDlpErrorKind.AuthenticationRequired,
                InstagramRestrictedMessage,
                PlatformType.Instagram);
        }

        // 12. Autenticação exigida em outras plataformas ou plataforma desconhecida (nunca Stories do Instagram)
        if (HasAuthenticationOrUnreachableSignal(normalized) ||
            normalized.Contains("instagram api is not granting access") ||
            normalized.Contains("empty media response"))
        {
            if (normalized.Contains("instagram api is not granting access") ||
                normalized.Contains("empty media response"))
            {
                return new YtDlpErrorClassification(
                    YtDlpErrorKind.AuthenticationRequired,
                    InstagramRestrictedMessage,
                    PlatformType.Instagram);
            }

            return new YtDlpErrorClassification(
                YtDlpErrorKind.AuthenticationRequired,
                GenericAuthRequiredMessage,
                platform);
        }

        // 13. Remoção / indisponibilidade
        if (normalized.Contains("this video has been removed") ||
            normalized.Contains("video has been removed"))
        {
            return new YtDlpErrorClassification(
                YtDlpErrorKind.ContentRemoved,
                "Este vídeo foi removido pelo YouTube ou pelo criador.",
                platform);
        }

        if (normalized.Contains("post has been removed") ||
            normalized.Contains("media has been deleted"))
        {
            return new YtDlpErrorClassification(
                YtDlpErrorKind.ContentRemoved,
                "Esta publicação foi removida pelo autor ou pela plataforma.",
                platform);
        }

        if (normalized.Contains("video unavailable") ||
            normalized.Contains("is unavailable") ||
            normalized.Contains("not available") ||
            normalized.Contains("video is unavailable"))
        {
            var unavailableMsg = platform is PlatformType.YouTube or PlatformType.Unknown
                ? "Este vídeo não está disponível no YouTube."
                : "Este vídeo não está disponível na plataforma.";

            return new YtDlpErrorClassification(
                YtDlpErrorKind.VideoUnavailable,
                unavailableMsg,
                platform);
        }

        // 14. Erro de rede
        if (normalized.Contains("unable to download") ||
            normalized.Contains("no internet") ||
            normalized.Contains("failed to establish a new connection") ||
            normalized.Contains("getaddrinfo failed") ||
            normalized.Contains("timed out") ||
            normalized.Contains("connection reset"))
        {
            var networkMsg = platform is PlatformType.YouTube or PlatformType.Unknown
                ? "Falha de conexão com o YouTube. Verifique sua conexão com a internet."
                : "Falha de conexão com a plataforma. Verifique sua conexão com a internet.";

            return new YtDlpErrorClassification(
                YtDlpErrorKind.NetworkError,
                networkMsg,
                platform);
        }

        // 15. URL inválida
        if (normalized.Contains("incomplete youtube id") ||
            normalized.Contains("is not a valid url"))
        {
            var invalidUrlMsg = platform is PlatformType.YouTube or PlatformType.Unknown
                ? "A URL informada não é válida para o YouTube."
                : "A URL informada não é válida.";

            return new YtDlpErrorClassification(
                YtDlpErrorKind.InvalidUrl,
                invalidUrlMsg,
                platform);
        }

        // 16. Acesso recusado (HTTP 403)
        if (normalized.Contains("http error 403"))
        {
            var forbiddenMsg = platform is PlatformType.YouTube or PlatformType.Unknown
                ? "O YouTube recusou o acesso (HTTP 403). Tente atualizar o yt-dlp nas configurações."
                : "A plataforma recusou o acesso (HTTP 403). Tente novamente mais tarde.";

            return new YtDlpErrorClassification(
                YtDlpErrorKind.AccessDenied,
                forbiddenMsg,
                platform);
        }

        // 17. Disco cheio
        if (normalized.Contains("disk full") ||
            normalized.Contains("there is not enough space on the disk"))
        {
            return new YtDlpErrorClassification(
                YtDlpErrorKind.DiskFull,
                "Não há espaço em disco suficiente para completar o download.",
                platform);
        }

        // 18. Fallback genérico preservando a última linha ERROR: relevante (prioriza stderr)
        var fallbackLine = ExtractLastErrorLine(context.StandardError)
            ?? ExtractLastErrorLine(context.StandardOutput);

        if (!string.IsNullOrWhiteSpace(fallbackLine))
        {
            return new YtDlpErrorClassification(
                YtDlpErrorKind.Unknown,
                SanitizeForLog(fallbackLine),
                platform);
        }

        var defaultMsg = platform is PlatformType.YouTube or PlatformType.Unknown
            ? "O YouTube retornou um erro ao processar o vídeo. Verifique os logs para detalhes técnicos."
            : "A plataforma retornou um erro ao processar a mídia. Verifique os logs para detalhes técnicos.";

        return new YtDlpErrorClassification(
            YtDlpErrorKind.Unknown,
            defaultMsg,
            platform);
    }

    public static string CombineProcessOutput(string? standardError, string? standardOutput)
    {
        bool hasErr = !string.IsNullOrWhiteSpace(standardError);
        bool hasOut = !string.IsNullOrWhiteSpace(standardOutput);

        if (hasErr && hasOut)
        {
            return string.Concat(standardError!.TrimEnd(), Environment.NewLine, standardOutput!.TrimStart());
        }

        if (hasErr)
        {
            return standardError!;
        }

        if (hasOut)
        {
            return standardOutput!;
        }

        return string.Empty;
    }

    public static string NormalizeForMatching(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        var sb = new StringBuilder(input.Length);
        foreach (var ch in input.ToLowerInvariant())
        {
            // Remove variantes de apóstrofo (ASCII, tipográficos U+2018/U+2019/etc.) e U+FFFD
            // para que "you're", "you’re", "youre" e "youre" normalizem para "youre".
            if (ch is '\'' or '`' or '\u2018' or '\u2019' or '\u201A' or '\u201B' or '\u02BC' or '\uFFFD')
            {
                continue;
            }

            sb.Append(ch);
        }

        return MultiWhitespaceRegex.Replace(sb.ToString(), " ").Trim();
    }

    public static string SanitizeForLog(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        var result = SensitiveHeaderRegex.Replace(input, "$1: [REDACTED]");
        result = SensitiveCookiesArgRegex.Replace(result, "$1[REDACTED]");
        result = EphemeralLeaseFileRegex.Replace(result, "[REDACTED_SESSION_FILE]");
        return result;
    }

    internal static PlatformType ResolveEffectivePlatform(YtDlpErrorContext context, string lowerRaw)
    {
        if (context.Platform != PlatformType.Unknown)
        {
            return context.Platform;
        }

        if (!string.IsNullOrWhiteSpace(context.Url))
        {
            var fromUrl = PlatformDetector.DetectPlatform(context.Url);
            if (fromUrl != PlatformType.Unknown)
            {
                return fromUrl;
            }
        }

        if (lowerRaw.Contains("[youtube") || lowerRaw.Contains("youtube.com/") || lowerRaw.Contains("youtu.be/"))
        {
            return PlatformType.YouTube;
        }

        if (lowerRaw.Contains("[instagram") || lowerRaw.Contains("instagram.com/"))
        {
            return PlatformType.Instagram;
        }

        if (lowerRaw.Contains("[twitter") || lowerRaw.Contains("twitter.com/") || lowerRaw.Contains("x.com/"))
        {
            return PlatformType.Twitter;
        }

        if (lowerRaw.Contains("[tiktok") || lowerRaw.Contains("tiktok.com/"))
        {
            return PlatformType.TikTok;
        }

        return PlatformType.Unknown;
    }

    private static bool IsYouTubeAntiBotSignal(string normalized)
    {
        bool hasSignInConfirm = normalized.Contains("sign in to confirm");
        bool hasNotABot = normalized.Contains("not a bot");

        if (hasSignInConfirm && hasNotABot)
        {
            return true;
        }

        if (normalized.Contains("bot detection"))
        {
            return true;
        }

        if (normalized.Contains("login_required"))
        {
            return true;
        }

        return false;
    }

    private static bool HasInstagramStoryEvidence(string? url, string lowerRaw)
    {
        if (!string.IsNullOrWhiteSpace(url) &&
            url.Contains("/stories/", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return lowerRaw.Contains("[instagram:story]") ||
               lowerRaw.Contains("instagram.com/stories/");
    }

    private static bool HasAuthenticationOrUnreachableSignal(string normalized)
    {
        return normalized.Contains("this content is unreachable") ||
               normalized.Contains("use --cookies-from-browser") ||
               normalized.Contains("use --cookies") ||
               normalized.Contains("login required") ||
               normalized.Contains("login_required") ||
               normalized.Contains("requires login") ||
               normalized.Contains("requiring login") ||
               normalized.Contains("authentication required");
    }

    private static string? ExtractLastErrorLine(string? streamText)
    {
        if (string.IsNullOrWhiteSpace(streamText))
        {
            return null;
        }

        var trimmed = streamText.TrimStart();
        if (trimmed.StartsWith('{') || trimmed.StartsWith('['))
        {
            return null;
        }

        var lines = streamText
            .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .Where(l => l.StartsWith("ERROR:", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (lines.Count == 0)
        {
            return null;
        }

        var last = lines[^1];
        var stripped = last.Length >= 6 ? last[6..].Trim() : string.Empty;
        return string.IsNullOrWhiteSpace(stripped) ? null : stripped;
    }
}

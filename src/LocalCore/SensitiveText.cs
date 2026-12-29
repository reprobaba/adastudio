using System;
using System.Text.RegularExpressions;

namespace AdaStudio.LocalCore;

// Defense in depth for accidental pastes. The credentials dialog is the only key input.
internal static class SensitiveText
{
    internal const string Notice="Bu metin bir anahtar veya parola içeriyor olabilir. Gizli değeri kaldır. Sağlayıcı anahtarını yalnız Ayarlar’daki anahtar penceresine gir.";
    static readonly Regex Pattern=new(
        """(?i)(?:\b(?:sk-(?:proj-|ant-|or-v1-)?[a-z0-9_-]{20,}|AIza[a-z0-9_-]{30,}|gh[pousr]_[a-z0-9]{30,}|github_pat_[a-z0-9_]{30,}|bearer\s+[a-z0-9._~-]{16,})|\b(?:api[ _-]?(?:key|anahtar[ıi]m?)|password|access_token|client_secret|parola[m]?|[şs]ifre[m]?)["']?\s*[:=]\s*["']?[^\s"']{4,}|-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----)""",
        RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(250));
    internal static bool LooksSensitive(string text)=>!string.IsNullOrEmpty(text)&&Pattern.IsMatch(text);
    internal static void Check(string text)
    {
        if(LooksSensitive(text))throw new InvalidOperationException(Notice);
    }
}

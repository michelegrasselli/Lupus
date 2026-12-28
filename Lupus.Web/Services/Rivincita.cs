using Lupus.Core;

namespace Lupus.Web.Services;

/// <summary>
/// Il tavolo di una partita finita, pronto da riproporre nella Home: persone
/// nell'ordine in cui siedono, ruoli di partenza e tipo di narratore.
/// </summary>
public sealed record Rivincita(
    IReadOnlyList<(string Nome, bool IsAi)> Posti,
    IReadOnlyDictionary<Ruolo, int> Composizione,
    bool NarratoreAi,
    int SecondiDibattito)
{
    public static string Url(string codice, string hostToken) => $"/?rigioca={codice}&h={hostToken}";
}

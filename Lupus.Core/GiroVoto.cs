namespace Lupus.Core;

/// <summary>
/// L'ordine con cui i vivi votano al rogo. I giocatori siedono in cerchio
/// nell'ordine di <see cref="Partita.Giocatori"/>: il giro parte da uno di
/// loro e prosegue in senso orario o antiorario, saltando i morti.
/// </summary>
public sealed record GiroVoto(IReadOnlyList<string> Ordine, bool Orario)
{
    public static readonly GiroVoto Vuoto = new(Array.Empty<string>(), true);

    /// <summary>Partenza e verso scelti a caso tra i vivi.</summary>
    public static GiroVoto Casuale(Partita p)
    {
        var vivi = p.Vivi.ToList();
        return vivi.Count == 0
            ? Vuoto
            : Crea(p, vivi[Random.Shared.Next(vivi.Count)].Id, Random.Shared.Next(2) == 0);
    }

    public static GiroVoto Crea(Partita p, string primoId, bool orario)
    {
        var vivi = p.Vivi.Select(g => g.Id).ToList();
        var inizio = vivi.IndexOf(primoId);
        if (inizio < 0) return Vuoto;

        var passo = orario ? 1 : -1;
        var ordine = Enumerable.Range(0, vivi.Count)
            .Select(i => vivi[(inizio + passo * i + vivi.Count * 2) % vivi.Count])
            .ToList();

        return new GiroVoto(ordine, orario);
    }
}

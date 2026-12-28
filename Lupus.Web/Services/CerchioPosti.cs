namespace Lupus.Web.Services;

/// <summary>
/// Dispone N rettangoli attorno a un tavolo, in senso orario a partire
/// dall'alto, senza sovrapposizioni. Il cerchio si allunga in verticale quando
/// i giocatori sono tanti o lo schermo è stretto.
/// </summary>
public static class CerchioPosti
{
    /// <param name="Altezza">Altezza del tavolo in pixel.</param>
    /// <param name="Posti">Scostamento in pixel di ogni rettangolo dal centro.</param>
    public sealed record Disposizione(int Altezza, IReadOnlyList<(int X, int Y)> Posti);

    private const int Margine = 10;
    private const int Campioni = 1440;

    public static Disposizione Calcola(int numero, int larghezza, int larghezzaPosto, int altezzaPosto)
    {
        var raggioXMassimo = (larghezza - larghezzaPosto) / 2.0;

        for (var raggioY = altezzaPosto * 1.7; ; raggioY += 6)
        {
            var raggioX = Math.Min(raggioXMassimo, raggioY * 1.4);
            var posti = Disponi(numero, raggioX, raggioY, larghezzaPosto + Margine, altezzaPosto + Margine);

            if (posti != null || raggioY > 4000)
                return new Disposizione(
                    (int)Math.Ceiling(raggioY * 2 + altezzaPosto + Margine),
                    posti ?? new List<(int X, int Y)>());
        }
    }

    /// <summary>
    /// Distribuisce i posti sull'ellisse a passi uguali, misurati in
    /// "rettangoli": così in alto contano le larghezze, ai lati le altezze.
    /// Restituisce null se due posti si toccano.
    /// </summary>
    private static List<(int X, int Y)>? Disponi(int numero, double rx, double ry, double w, double h)
    {
        var punti = Enumerable.Range(0, Campioni + 1)
            .Select(i => 2 * Math.PI * i / Campioni)
            .Select(a => (X: rx * Math.Sin(a), Y: -ry * Math.Cos(a)))
            .ToList();

        var percorso = new double[Campioni + 1];
        for (var i = 1; i <= Campioni; i++)
        {
            var dx = Math.Abs(punti[i].X - punti[i - 1].X) / w;
            var dy = Math.Abs(punti[i].Y - punti[i - 1].Y) / h;
            percorso[i] = percorso[i - 1] + Math.Max(dx, dy);
        }

        var posti = new List<(int X, int Y)>();
        var indice = 0;
        for (var n = 0; n < numero; n++)
        {
            while (indice < Campioni && percorso[indice] < percorso[Campioni] * n / numero) indice++;
            posti.Add(((int)Math.Round(punti[indice].X), (int)Math.Round(punti[indice].Y)));
        }

        for (var a = 0; a < numero; a++)
            for (var b = a + 1; b < numero; b++)
                if (Math.Abs(posti[a].X - posti[b].X) < w - 2 && Math.Abs(posti[a].Y - posti[b].Y) < h - 2)
                    return null;

        return posti;
    }
}

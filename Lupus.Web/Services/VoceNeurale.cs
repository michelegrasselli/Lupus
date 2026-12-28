using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace Lupus.Web.Services;

/// <summary>Un tratto di battuta: il testo e l'identificativo del suo audio.</summary>
public sealed record Pezzo(string Id, string Testo);

/// <summary>
/// La voce del Narratore AI: trasforma le battute in audio qui sul PC, senza
/// internet. Il browser scarica i pezzi da <c>/voce/{id}</c> e li suona. Se il
/// modello non c'è (vedi <c>scarica-voce.ps1</c>) non prepara nulla e il
/// browser ripiega sulla propria sintesi vocale.
///
/// Gli identificativi sono casuali: un audio preparato in anticipo non si può
/// ascoltare prima che la battuta venga detta.
/// </summary>
public sealed class VoceNeurale : IDisposable
{
    private const int MassimoAudio = 300;

    private readonly string? _cartella;
    private readonly ILogger<VoceNeurale> _logger;
    private readonly Lazy<Task<Sintetizzatore?>> _motore;
    private readonly SemaphoreSlim _uno = new(1);
    private readonly object _sync = new();
    private readonly Dictionary<string, Pezzo> _perTesto = new();
    private readonly Queue<Pezzo> _ordine = new();
    private readonly ConcurrentDictionary<string, Task<byte[]?>> _audio = new();

    public VoceNeurale(IWebHostEnvironment ambiente, ILogger<VoceNeurale> logger)
    {
        _logger = logger;
        _cartella = new[] { ambiente.ContentRootPath, AppContext.BaseDirectory }
            .Select(c => Path.Combine(c, "voce"))
            .FirstOrDefault(c => File.Exists(Path.Combine(c, "vector_estimator.onnx")));
        _motore = new(() => Task.Run(Carica));

        if (_cartella == null)
            logger.LogWarning("Modello della voce non trovato: il narratore userà la voce del browser. Esegui scarica-voce.ps1.");
    }

    public bool Disponibile => _cartella != null;

    /// <summary>
    /// Mette in lavorazione una battuta e restituisce subito i suoi pezzi. Una
    /// frase già preparata non si ricalcola.
    /// </summary>
    public IReadOnlyList<Pezzo> Prepara(string testo)
    {
        if (!Disponibile) return [];

        lock (_sync)
        {
            return Spezza(testo).Select(frase =>
            {
                if (_perTesto.TryGetValue(frase, out var pronto)) return pronto;

                var pezzo = new Pezzo(Guid.NewGuid().ToString("N"), frase);
                _perTesto[frase] = pezzo;
                _audio[pezzo.Id] = GeneraAsync(frase);
                _ordine.Enqueue(pezzo);
                if (_ordine.Count > MassimoAudio)
                {
                    var vecchio = _ordine.Dequeue();
                    _perTesto.Remove(vecchio.Testo);
                    _audio.TryRemove(vecchio.Id, out _);
                }

                return pezzo;
            }).ToList();
        }
    }

    /// <summary>L'audio WAV di un pezzo, appena è pronto; null se non esiste.</summary>
    public Task<byte[]?> AudioAsync(string id) =>
        _audio.TryGetValue(id, out var audio) ? audio : Task.FromResult<byte[]?>(null);

    /// <summary>
    /// Una frase per pezzo, così la prima parte presto; le frasi molto brevi
    /// si uniscono alla successiva, perché da sole suonano male.
    /// </summary>
    internal static List<string> Spezza(string testo)
    {
        var pezzi = new List<string>();
        foreach (Match frase in Regex.Matches(testo, @"[^.!?]+[.!?]*"))
        {
            var pulita = frase.Value.Trim();
            if (pulita.Length == 0) continue;
            if (pezzi.Count > 0 && (pezzi[^1].Length < 30 || pulita.Length < 15)) pezzi[^1] += " " + pulita;
            else pezzi.Add(pulita);
        }

        return pezzi;
    }

    private async Task<byte[]?> GeneraAsync(string testo)
    {
        await Task.Yield();
        await _uno.WaitAsync();
        try
        {
            var motore = await _motore.Value;
            return motore == null ? null : await Task.Run(() => motore.Pronuncia(testo));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Una battuta del narratore non è diventata voce.");
            return null;
        }
        finally
        {
            _uno.Release();
        }
    }

    private Sintetizzatore? Carica()
    {
        try
        {
            return new Sintetizzatore(_cartella!);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Il modello della voce non si carica: il narratore userà la voce del browser.");
            return null;
        }
    }

    public void Dispose()
    {
        if (_motore.IsValueCreated && _motore.Value.IsCompletedSuccessfully) _motore.Value.Result?.Dispose();
    }

    /// <summary>
    /// Supertonic 3 con ONNX Runtime. Ricavato dall'esempio C# ufficiale
    /// (Copyright (c) 2025 Supertone Inc., licenza MIT).
    /// </summary>
    private sealed class Sintetizzatore : IDisposable
    {
        // La voce scelta: M5 letta un po' più in fretta e poi rallentata. Il
        // rallentamento abbassa insieme altezza e risonanze, come un torace più
        // grande, e il ritmo resta quello di chi parla senza fretta.
        private const double Profondita = 0.93;
        private const double Ritmo = 0.97;
        private const double Calore = 3;
        private const int Passi = 12;
        private const int FrequenzaUscita = 24000;

        private readonly InferenceSession _durata, _testo, _stima, _vocoder;
        private readonly long[] _indici;
        private readonly DenseTensor<float> _stile, _stileDurata;
        private readonly int _frequenza, _blocco, _canali;

        public Sintetizzatore(string cartella)
        {
            string File_(string nome) => Path.Combine(cartella, nome);

            using var cfg = JsonDocument.Parse(File.ReadAllText(File_("tts.json")));
            var ae = cfg.RootElement.GetProperty("ae");
            var ttl = cfg.RootElement.GetProperty("ttl");
            var compressione = ttl.GetProperty("chunk_compress_factor").GetInt32();
            _frequenza = ae.GetProperty("sample_rate").GetInt32();
            _blocco = ae.GetProperty("base_chunk_size").GetInt32() * compressione;
            _canali = ttl.GetProperty("latent_dim").GetInt32() * compressione;

            _indici = JsonSerializer.Deserialize<long[]>(File.ReadAllText(File_("unicode_indexer.json")))!;

            using var stile = JsonDocument.Parse(File.ReadAllText(File_("M5.json")));
            _stile = LeggiStile(stile.RootElement.GetProperty("style_ttl"));
            _stileDurata = LeggiStile(stile.RootElement.GetProperty("style_dp"));

            _durata = new InferenceSession(File_("duration_predictor.onnx"));
            _testo = new InferenceSession(File_("text_encoder.onnx"));
            _stima = new InferenceSession(File_("vector_estimator.onnx"));
            _vocoder = new InferenceSession(File_("vocoder.onnx"));
        }

        public byte[] Pronuncia(string testo)
        {
            var ids = Codifica(testo);
            var idsTesto = new DenseTensor<long>(ids, [1, ids.Length]);
            var mascheraTesto = Pieno(1f, 1, 1, ids.Length);

            using var uscitaDurata = _durata.Run(
            [
                NamedOnnxValue.CreateFromTensor("text_ids", idsTesto),
                NamedOnnxValue.CreateFromTensor("style_dp", _stileDurata),
                NamedOnnxValue.CreateFromTensor("text_mask", mascheraTesto)
            ]);
            var secondi = uscitaDurata.First(o => o.Name == "duration").AsTensor<float>().First() / (Ritmo / Profondita);

            using var uscitaTesto = _testo.Run(
            [
                NamedOnnxValue.CreateFromTensor("text_ids", idsTesto),
                NamedOnnxValue.CreateFromTensor("style_ttl", _stile),
                NamedOnnxValue.CreateFromTensor("text_mask", mascheraTesto)
            ]);
            var senso = uscitaTesto.First(o => o.Name == "text_emb").AsTensor<float>();

            // Si parte da rumore casuale e lo si ripulisce a passi: la stessa
            // frase non viene mai letta due volte allo stesso modo.
            var campioni = (int)(secondi * _frequenza);
            var lunghezza = (campioni + _blocco - 1) / _blocco;
            var latente = new DenseTensor<float>([1, _canali, lunghezza]);
            for (var i = 0; i < latente.Length; i++) latente.SetValue(i, Gaussiano());
            var mascheraLatente = Pieno(1f, 1, 1, lunghezza);

            for (var passo = 0; passo < Passi; passo++)
            {
                using var uscita = _stima.Run(
                [
                    NamedOnnxValue.CreateFromTensor("noisy_latent", latente),
                    NamedOnnxValue.CreateFromTensor("text_emb", senso),
                    NamedOnnxValue.CreateFromTensor("style_ttl", _stile),
                    NamedOnnxValue.CreateFromTensor("text_mask", mascheraTesto),
                    NamedOnnxValue.CreateFromTensor("latent_mask", mascheraLatente),
                    NamedOnnxValue.CreateFromTensor("total_step", Pieno(Passi, 1)),
                    NamedOnnxValue.CreateFromTensor("current_step", Pieno(passo, 1))
                ]);
                latente = new DenseTensor<float>(
                    uscita.First(o => o.Name == "denoised_latent").AsTensor<float>().ToArray(), [1, _canali, lunghezza]);
            }

            using var uscitaVoce = _vocoder.Run([NamedOnnxValue.CreateFromTensor("latent", latente)]);
            var onda = uscitaVoce.First(o => o.Name == "wav_tts").AsTensor<float>().ToArray();

            var voce = Rallenta(onda.AsSpan(0, Math.Min(campioni, onda.Length)), _frequenza * Profondita / FrequenzaUscita);
            Scalda(voce);
            Livella(voce);
            return Wav(voce);
        }

        public void Dispose()
        {
            _durata.Dispose();
            _testo.Dispose();
            _stima.Dispose();
            _vocoder.Dispose();
        }

        // --- Testo -------------------------------------------------------

        /// <summary>I nomi li scrivono i giocatori: ciò che non si legge si salta.</summary>
        private long[] Codifica(string testo)
        {
            testo = testo.Replace('’', '\'').Replace('‘', '\'').Replace('`', '\'')
                .Replace('“', '"').Replace('”', '"').Replace('–', '-').Replace('—', '-');
            testo = Regex.Replace(testo, @"[_\[\]<>|/#\\@]", " ").Normalize(NormalizationForm.FormKD);
            testo = Regex.Replace(testo, @"\s+", " ").Trim();
            if (testo.Length == 0 || !".!?".Contains(testo[^1])) testo += ".";

            return $"<it>{testo}</it>".Where(c => c < _indici.Length && _indici[c] >= 0).Select(c => _indici[c]).ToArray();
        }

        // --- Suono -------------------------------------------------------

        /// <summary>Ricampiona con un filtro a seno cardinale: più lento, più grave.</summary>
        private static float[] Rallenta(ReadOnlySpan<float> x, double passo)
        {
            const int raggio = 24;
            var taglio = Math.Min(1, 1 / passo) * 0.95;
            var y = new float[(int)(x.Length / passo)];
            for (var i = 0; i < y.Length; i++)
            {
                double t = i * passo, somma = 0;
                var centro = (int)t;
                for (var k = Math.Max(0, centro - raggio); k <= Math.Min(x.Length - 1, centro + raggio); k++)
                {
                    var d = t - k;
                    var seno = Math.Abs(d) < 1e-9 ? taglio : Math.Sin(Math.PI * taglio * d) / (Math.PI * d);
                    somma += x[k] * seno * (0.5 + 0.5 * Math.Cos(Math.PI * d / (raggio + 1)));
                }

                y[i] = (float)somma;
            }

            return y;
        }

        /// <summary>Più corpo in basso, meno sibili e un filo di grana.</summary>
        private static void Scalda(float[] x)
        {
            Mensola(x, 170, Calore, bassi: true);
            Mensola(x, 4500, -Calore * 0.6, bassi: false);
            const double spinta = 1 + Calore * 0.25;
            for (var i = 0; i < x.Length; i++) x[i] = (float)(Math.Tanh(x[i] * spinta + 0.015 * Calore) / spinta);
            var media = x.Length == 0 ? 0 : x.Average();
            for (var i = 0; i < x.Length; i++) x[i] -= media;
        }

        private static void Mensola(float[] x, double frequenza, double decibel, bool bassi)
        {
            var a = Math.Pow(10, decibel / 40);
            var w = 2 * Math.PI * frequenza / FrequenzaUscita;
            var c = Math.Cos(w);
            var q = Math.Sqrt(2 * a) * Math.Sin(w);
            var z = bassi ? 1 : -1;
            double b0 = a * (a + 1 - z * (a - 1) * c + q), b1 = z * 2 * a * (a - 1 - z * (a + 1) * c),
                b2 = a * (a + 1 - z * (a - 1) * c - q), a0 = a + 1 + z * (a - 1) * c + q,
                a1 = -z * 2 * (a - 1 + z * (a + 1) * c), a2 = a + 1 + z * (a - 1) * c - q;
            double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
            for (var i = 0; i < x.Length; i++)
            {
                double v = x[i], y = (b0 * v + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2) / a0;
                (x2, x1, y2, y1) = (x1, v, y1, y);
                x[i] = (float)y;
            }
        }

        /// <summary>Tutte le frasi allo stesso volume, senza distorcere.</summary>
        private static void Livella(float[] x)
        {
            double energia = 0, picco = 1e-6;
            var voce = 1;
            foreach (var v in x)
            {
                picco = Math.Max(picco, Math.Abs(v));
                if (Math.Abs(v) > 0.01) { energia += v * v; voce++; }
            }

            var guadagno = Math.Min(0.13 / Math.Sqrt(energia / voce + 1e-9), 0.95 / picco);
            for (var i = 0; i < x.Length; i++) x[i] = (float)(x[i] * guadagno);
        }

        private static byte[] Wav(float[] x)
        {
            using var memoria = new MemoryStream(44 + x.Length * 2);
            using var w = new BinaryWriter(memoria);
            w.Write("RIFF"u8); w.Write(36 + x.Length * 2); w.Write("WAVEfmt "u8);
            w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(FrequenzaUscita); w.Write(FrequenzaUscita * 2); w.Write((short)2); w.Write((short)16);
            w.Write("data"u8); w.Write(x.Length * 2);
            foreach (var v in x) w.Write((short)(Math.Clamp(v, -1, 1) * 32767));
            w.Flush();
            return memoria.ToArray();
        }

        // --- Utilità -----------------------------------------------------

        private static float Gaussiano() => (float)(
            Math.Sqrt(-2 * Math.Log(1 - Random.Shared.NextDouble())) * Math.Cos(2 * Math.PI * Random.Shared.NextDouble()));

        private static DenseTensor<float> Pieno(float valore, params int[] forma)
        {
            var t = new DenseTensor<float>(forma);
            t.Fill(valore);
            return t;
        }

        private static DenseTensor<float> LeggiStile(JsonElement stile) => new(
            stile.GetProperty("data").EnumerateArray()
                .SelectMany(a => a.EnumerateArray()).SelectMany(b => b.EnumerateArray())
                .Select(v => v.GetSingle()).ToArray(),
            stile.GetProperty("dims").EnumerateArray().Select(v => v.GetInt32()).ToArray());
    }
}

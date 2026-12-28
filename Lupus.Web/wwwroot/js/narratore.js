// Voce e musica del Narratore AI. Gira solo sul dispositivo messo sul tavolo.
// La voce è la sintesi vocale del browser; musica e suoni del bosco nascono
// qui, nota per nota: la musica è un anello che si ripete senza stacchi, i
// suoni arrivano a caso, ogni volta un po' diversi.
window.lupusNarratore = (function () {
    'use strict';

    const CHIAVE = 'lupus.narratore.v1';
    const impostazioni = Object.assign(
        { voce: '', volumeVoce: 1, volumeMusica: 0.35, volumeSuoni: 0.6 },
        leggi());

    let ponte = null;           // riferimento al componente Blazor
    let battitoTimer = null;
    let ctx = null;
    let uscitaMusica = null;    // volume scelto dall'utente
    let uscitaSuoni = null;     // grilli, gufi, ululati, campane
    let attenuatore = null;     // si abbassa mentre il narratore parla
    let suoni = {};             // i suoni già calcolati
    let suoniTimer = null;
    let tappeto = null;         // i grilli in corso
    let notte = null;           // null finché la partita non è avviata
    let scenaSuonata = null;
    let ultimoSuono = '';
    let musicaAvviata = false;
    let sbloccato = false;
    let voceMia = false;        // questo dispositivo è quello che parla
    let blocco = null;          // wake lock dello schermo
    let corrente = 0;
    let conclusa = 0;
    let frasi = [];             // tenute vive: Chrome altrimenti perde onend

    function leggi() {
        try { return JSON.parse(localStorage.getItem(CHIAVE)) || {}; } catch (e) { return {}; }
    }

    function salva() {
        try { localStorage.setItem(CHIAVE, JSON.stringify(impostazioni)); } catch (e) { /* storage bloccato */ }
    }

    // --- Collegamento con la pagina ---------------------------------------

    function avvia(riferimento) {
        ferma();
        ponte = riferimento;
        corrente = conclusa = 0;
        document.addEventListener('click', gesto, true);
        document.addEventListener('visibilitychange', tieniAcceso);
        if (window.speechSynthesis) speechSynthesis.onvoiceschanged = comunicaVoci;
        battitoTimer = setInterval(battito, 3000);

        // Arrivando dalla home la pagina ha già ricevuto un tocco: di solito
        // il browser lascia partire l'audio senza chiederne un altro.
        if (navigator.userActivation && navigator.userActivation.hasBeenActive) sblocca();
        comunicaVoci();
        return { sbloccato: false, volumeVoce: impostazioni.volumeVoce, volumeMusica: impostazioni.volumeMusica, volumeSuoni: impostazioni.volumeSuoni,
            edgeUrl: linkEdge() };
    }

    function ferma() {
        ponte = null;
        clearInterval(battitoTimer);
        clearTimeout(suoniTimer);
        document.removeEventListener('click', gesto, true);
        document.removeEventListener('visibilitychange', tieniAcceso);
        if (window.speechSynthesis) speechSynthesis.cancel();
        frasi = [];
        if (blocco) { blocco.release().catch(function () { }); blocco = null; }
        if (ctx) { ctx.close().catch(function () { }); ctx = null; }
        musicaAvviata = sbloccato = voceMia = false;
        tappeto = notte = scenaSuonata = null;
        suoni = {};
    }

    async function battito(prendi) {
        if (!ponte || !sbloccato) return;
        const mio = ponte;
        try {
            const mia = await mio.invokeMethodAsync('Battito', corrente, conclusa, prendi === true);
            if (ponte !== mio) return;
            voceMia = mia;
            if (!mia && window.speechSynthesis) speechSynthesis.cancel();
            regolaMusica(1.5);
        } catch (e) {
            // Connessione caduta: il server ferma la partita e la riprende al ritorno.
        }
    }

    // --- Sblocco dell'audio: serve un tocco -------------------------------

    function gesto() {
        // iOS concede la voce solo se la prima frase nasce dentro un tocco.
        if (!sbloccato && window.speechSynthesis) {
            const vuota = new SpeechSynthesisUtterance(' ');
            vuota.volume = 0;
            speechSynthesis.speak(vuota);
        }
        sblocca();
        tieniAcceso();
    }

    async function sblocca() {
        const Audio = window.AudioContext || window.webkitAudioContext;
        if (!ctx && Audio) {
            ctx = new Audio();
            attenuatore = ctx.createGain();
            uscitaMusica = ctx.createGain();
            uscitaMusica.gain.value = 0;
            uscitaSuoni = ctx.createGain();
            uscitaSuoni.gain.value = 0;
            uscitaMusica.connect(attenuatore);
            uscitaSuoni.connect(attenuatore);
            attenuatore.connect(ctx.destination);
        }
        if (ctx && ctx.state !== 'running') {
            // Senza un tocco Chrome lascia resume() in sospeso: non si aspetta oltre.
            const attesa = new Promise(function (ok) { setTimeout(ok, 1000); });
            await Promise.race([ctx.resume().catch(function () { }), attesa]);
        }
        if (sbloccato || !ponte || (ctx && ctx.state !== 'running')) return;

        sbloccato = true;
        await tieniAcceso();
        try { await ponte.invokeMethodAsync('Sbloccato', !!blocco, !!window.speechSynthesis); } catch (e) { /* riprova il battito */ }
        await battito(true);
        avviaMusica();
    }

    async function tieniAcceso() {
        if (document.visibilityState !== 'visible' || !navigator.wakeLock || (blocco && !blocco.released)) return;
        try { blocco = await navigator.wakeLock.request('screen'); } catch (e) { blocco = null; }
    }

    // --- Voce ---------------------------------------------------------------

    function vociItaliane() {
        if (!window.speechSynthesis) return [];
        return speechSynthesis.getVoices()
            .filter(function (v) { return /^it\b/i.test(v.lang.replace('_', '-')); })
            .sort(function (a, b) { return punteggio(b) - punteggio(a); });
    }

    function naturale(v) { return /natural|neural|premium|enhanced|migliorata/i.test(v.name); }

    // Prima le voci maschili, e tra queste le neurali: Giuseppe è la più calda
    // ed espressiva, Diego la segue.
    function punteggio(v) {
        let p = 0;
        if (naturale(v)) p += 50;
        if (/diego|giuseppe|benigno|calimero|cataldo|cosimo|gianni|lisandro|rinaldo|luca/i.test(v.name)) p += 60;
        if (/giuseppe/i.test(v.name)) p += 5;
        if (/diego/i.test(v.name)) p += 3;
        if (/google/i.test(v.name)) p += 20;
        if (v.localService) p += 1;
        return p;
    }

    // Su Windows le voci naturali esistono solo in Edge: dagli altri browser si
    // offre di riaprire lì questa stessa pagina.
    function linkEdge() {
        return /Windows/.test(navigator.userAgent) && !/Edg\//.test(navigator.userAgent)
            ? 'microsoft-edge:' + location.href : null;
    }

    function voceScelta() {
        const voci = vociItaliane();
        return voci.find(function (v) { return v.name === impostazioni.voce; }) || voci[0] || null;
    }

    function comunicaVoci() {
        if (!ponte) return;
        const scelta = voceScelta();
        ponte.invokeMethodAsync('VociDisponibili',
            vociItaliane().map(function (v) { return v.name; }),
            scelta ? scelta.name : '').catch(function () { });
    }

    function parla(id, testo) {
        if (id <= corrente) return;
        corrente = id;
        pronuncia(testo).then(function () {
            conclusa = Math.max(conclusa, id);
            battito();
        });
    }

    async function pronuncia(testo) {
        // Alcune voci si interrompono dopo 15 secondi, quindi si spezza; ma le
        // frasi vicine restano insieme, perché l'intonazione scorra.
        const pezzi = [];
        (testo.match(/[^.!?]+[.!?]*/g) || [testo]).forEach(function (f) {
            const ultimo = pezzi.length - 1;
            if (ultimo >= 0 && pezzi[ultimo].length + f.length <= 130) pezzi[ultimo] += f;
            else pezzi.push(f);
        });
        if (window.speechSynthesis && speechSynthesis.speaking) speechSynthesis.cancel();
        attenua(true);
        for (const pezzo of pezzi) {
            const frase = pezzo.trim();
            if (!frase) continue;
            const voce = voceScelta();
            const riuscita = await pronunciaFrase(frase, voce);
            // Una voce di rete senza internet: si ripiega su una locale.
            if (!riuscita && voce && !voce.localService) {
                const locale = vociItaliane().find(function (v) { return v.localService; });
                if (locale) await pronunciaFrase(frase, locale);
                else await pausa(700 + frase.length * 65);
            }
            await pausa(250 + Math.random() * 350);
        }
        attenua(false);
    }

    function pronunciaFrase(testo, voce) {
        // Senza voce le frasi restano sullo schermo il tempo di leggerle.
        const lettura = 700 + testo.length * 65;
        if (!window.speechSynthesis) return pausa(lettura).then(function () { return true; });

        return new Promise(function (fatto) {
            const inizio = performance.now();
            const u = new SpeechSynthesisUtterance(testo);
            u.lang = 'it-IT';
            if (voce) u.voice = voce;
            // Le voci naturali rendono meglio quasi intatte: abbassarle molto le
            // fa suonare finte. Un filo di variazione evita la cantilena.
            const bella = voce && naturale(voce);
            u.rate = (bella ? 0.92 : 0.9) + Math.random() * 0.05;
            u.pitch = bella ? 0.95 : 0.85;
            u.volume = impostazioni.volumeVoce;

            let chiusa = false;
            const chiudi = function (esito) {
                if (chiusa) return;
                chiusa = true;
                clearTimeout(guardia);
                frasi = frasi.filter(function (x) { return x !== u; });
                fatto(esito);
            };
            // Se il browser dimentica di avvisare che ha finito, si va avanti.
            const guardia = setTimeout(function () { speechSynthesis.cancel(); chiudi(true); }, 5000 + testo.length * 170);
            // La voce non è uscita: si lascia comunque il tempo di leggere la
            // frase, a meno che non ci sia un'altra voce da provare subito.
            const muta = function () {
                const resto = Math.max(0, lettura - (performance.now() - inizio));
                pausa(voce && !voce.localService ? 0 : resto).then(function () { chiudi(false); });
            };
            u.onend = function () {
                // Alcuni browser senza motore vocale "finiscono" all'istante.
                if (performance.now() - inizio < lettura * 0.25) muta(); else chiudi(true);
            };
            u.onerror = function (e) {
                if (e.error === 'interrupted' || e.error === 'canceled') chiudi(true); else muta();
            };
            frasi.push(u);
            speechSynthesis.speak(u);
        });
    }

    function pausa(ms) {
        return new Promise(function (ok) { setTimeout(ok, ms); });
    }

    // --- Musica -------------------------------------------------------------

    function attenua(si) {
        if (ctx && attenuatore) attenuatore.gain.setTargetAtTime(si ? 0.45 : 1, ctx.currentTime, si ? 0.15 : 0.8);
    }

    function regolaMusica(tempo) {
        if (!ctx || !uscitaMusica) return;
        uscitaMusica.gain.setTargetAtTime(voceMia ? impostazioni.volumeMusica : 0, ctx.currentTime, tempo || 0.1);
        uscitaSuoni.gain.setTargetAtTime(voceMia ? impostazioni.volumeSuoni : 0, ctx.currentTime, tempo || 0.1);
    }

    async function avviaMusica() {
        if (musicaAvviata || !ctx) return;
        musicaAvviata = true;
        const mio = ctx;
        try {
            const anello = await componi();
            if (ctx !== mio) return;
            const sorgente = ctx.createBufferSource();
            sorgente.buffer = anello;
            sorgente.loop = true;
            sorgente.connect(uscitaMusica);
            sorgente.start();
            regolaMusica(2);
            await avviaSuoni();
        } catch (e) {
            console.warn('Musica del narratore non disponibile:', e);
        }
    }

    // Un bosco di notte in re minore: bordone di ghironda, vento, tamburo
    // lontano, un liuto che pizzica poche note e un flauto che risponde.
    const DURATA = 96;
    const CODA = 6;
    const FREQUENZA = 22050;

    async function componi() {
        const Offline = window.OfflineAudioContext || window.webkitOfflineAudioContext;
        const o = new Offline(2, (DURATA + CODA) * FREQUENZA, FREQUENZA);
        const caso = semeCasuale(1348);

        const uscita = o.createGain();
        uscita.connect(o.destination);
        const riverbero = o.createConvolver();
        riverbero.buffer = eco(o, caso);
        const ritorno = o.createGain();
        ritorno.gain.value = 0.9;
        riverbero.connect(ritorno).connect(uscita);

        // I suoni continui entrano mentre la loro coda esce: nell'anello le due
        // metà si sommano e la giuntura non si sente.
        const continui = o.createGain();
        continui.gain.setValueAtTime(0, 0);
        continui.gain.linearRampToValueAtTime(1, CODA);
        continui.gain.setValueAtTime(1, DURATA);
        continui.gain.linearRampToValueAtTime(0, DURATA + CODA);
        continui.connect(uscita);
        continui.connect(riverbero);

        bordone(o, continui);
        vento(o, continui, caso);

        const accordi = [
            [50, 57, 62, 65], [50, 58, 62, 65], [48, 55, 60, 64], [45, 57, 60, 64],
            [50, 57, 62, 65], [43, 55, 58, 62], [46, 53, 58, 62], [45, 52, 57, 61]
        ];
        accordi.forEach(function (note, i) { coro(o, riverbero, i * 12, note); });

        // [secondo, nota midi, intensità]
        const liuto = [
            [2, 62, 1], [3.5, 65, .7], [4.25, 64, .6], [5, 62, .8], [8, 57, .7],
            [14, 62, .9], [15.5, 65, .7], [17, 70, .8], [18.5, 69, .7], [20, 65, .6],
            [26, 67, .9], [27.5, 64, .7], [29, 60, .8], [32, 55, .6],
            [38, 64, .9], [39.5, 60, .7], [41, 57, .8], [44, 52, .6],
            [50, 62, 1], [51.5, 69, .8], [52.25, 67, .6], [53, 65, .7], [56, 62, .6],
            [62, 67, .9], [63.5, 70, .8], [65, 69, .7], [66.5, 67, .6], [68, 62, .7],
            [74, 65, .9], [75.5, 62, .7], [77, 58, .8], [80, 53, .6],
            [86, 64, .9], [87.5, 61, .8], [89, 57, .8], [92, 45, .7]
        ];
        const corde = {};
        liuto.forEach(function (n) {
            const s = o.createBufferSource();
            s.buffer = corde[n[1]] || (corde[n[1]] = corda(o, hz(n[1]), caso));
            const g = o.createGain();
            g.gain.value = 0.2 * n[2];
            const p = panorama(o, -0.35);
            s.connect(g).connect(p);
            p.connect(uscita);
            p.connect(riverbero);
            s.start(n[0]);
        });

        [[21, 74, 3], [24, 72, 2], [26, 69, 4], [45, 69, 2], [47, 72, 1.5], [48.5, 74, 4.5],
         [69, 77, 2.5], [71.5, 76, 1.5], [73, 74, 5], [88, 73, 2], [90, 69, 4]]
            .forEach(function (n) { flauto(o, uscita, riverbero, n[0], hz(n[1]), n[2], caso); });

        for (let t = 0; t < DURATA; t += 6) {
            tamburo(o, uscita, riverbero, t + 0.02, 0.5);
            if (t % 12 === 6) tamburo(o, uscita, riverbero, t + 0.8, 0.28);
        }

        return richiudi(await renderizza(o));
    }

    function renderizza(o) {
        // Safari più vecchi non restituiscono una promessa.
        return new Promise(function (ok, no) {
            o.oncomplete = function (e) { ok(e.renderedBuffer); };
            const p = o.startRendering();
            if (p && p.catch) p.catch(no);
        });
    }

    // Somma la coda all'inizio e porta il picco a un livello noto.
    function richiudi(intero) {
        const n = DURATA * FREQUENZA;
        const anello = ctx.createBuffer(2, n, FREQUENZA);
        let picco = 0;
        for (let c = 0; c < 2; c++) {
            const da = intero.getChannelData(c);
            const a = anello.getChannelData(c);
            a.set(da.subarray(0, n));
            for (let i = n; i < da.length; i++) a[i - n] += da[i];
            for (let i = 0; i < n; i++) picco = Math.max(picco, Math.abs(a[i]));
        }
        for (let c = 0; c < 2; c++) {
            const a = anello.getChannelData(c);
            for (let i = 0; i < n; i++) a[i] *= 0.8 / (picco || 1);
        }
        return anello;
    }

    function hz(midi) { return 440 * Math.pow(2, (midi - 69) / 12); }

    // Frequenze che compiono cicli interi in un giro dell'anello.
    function intera(f) { return Math.round(f * DURATA) / DURATA; }

    function semeCasuale(s) {
        return function () {
            s = (s + 0x6D2B79F5) | 0;
            let t = Math.imul(s ^ (s >>> 15), 1 | s);
            t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
            return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
        };
    }

    function panorama(o, valore) {
        if (!o.createStereoPanner) return o.createGain();
        const p = o.createStereoPanner();
        p.pan.value = valore;
        return p;
    }

    function eco(o, caso) {
        const n = Math.floor(3.5 * FREQUENZA);
        const b = o.createBuffer(2, n, FREQUENZA);
        for (let c = 0; c < 2; c++) {
            const d = b.getChannelData(c);
            let basso = 0;
            for (let i = 0; i < n; i++) {
                basso += 0.35 * ((caso() * 2 - 1) - basso);
                d[i] = basso * Math.pow(1 - i / n, 3);
            }
        }
        return b;
    }

    function bordone(o, uscita) {
        const filtro = o.createBiquadFilter();
        filtro.type = 'lowpass';
        filtro.frequency.value = 420;
        const onda = o.createOscillator();
        const ampiezza = o.createGain();
        onda.frequency.value = intera(1 / 16);
        ampiezza.gain.value = 170;
        onda.connect(ampiezza).connect(filtro.frequency);
        onda.start();
        const g = o.createGain();
        g.gain.value = 0.05;
        filtro.connect(g).connect(uscita);
        [[38, 0, .9], [38, .19, .7], [45, .11, .6], [50, -.13, .5], [50, .23, .35]].forEach(function (v) {
            const osc = o.createOscillator();
            osc.type = 'sawtooth';
            osc.frequency.value = intera(hz(v[0]) + v[1]);
            const l = o.createGain();
            l.gain.value = v[2];
            osc.connect(l).connect(filtro);
            osc.start();
        });
    }

    function vento(o, uscita, caso) {
        const n = (DURATA + CODA) * FREQUENZA;
        const giro = DURATA * FREQUENZA;
        const b = o.createBuffer(1, n, FREQUENZA);
        const d = b.getChannelData(0);
        for (let i = 0; i < n; i++) d[i] = i < giro ? caso() * 2 - 1 : d[i - giro];
        const s = o.createBufferSource();
        s.buffer = b;
        const f = o.createBiquadFilter();
        f.type = 'bandpass';
        f.Q.value = 1.6;
        f.frequency.value = 480;
        const g = o.createGain();
        g.gain.value = 0.02;
        [[3, 190, f.frequency], [5, 90, f.frequency], [4, 0.012, g.gain]].forEach(function (v) {
            const lfo = o.createOscillator();
            const a = o.createGain();
            lfo.frequency.value = v[0] / DURATA;
            a.gain.value = v[1];
            lfo.connect(a).connect(v[2]);
            lfo.start();
        });
        s.connect(f).connect(g).connect(uscita);
        s.start();
    }

    function coro(o, riverbero, t, note) {
        const f = o.createBiquadFilter();
        f.type = 'lowpass';
        f.frequency.value = 700;
        const g = o.createGain();
        g.gain.setValueAtTime(0, t);
        g.gain.linearRampToValueAtTime(0.022, t + 5);
        g.gain.setValueAtTime(0.022, t + 9);
        g.gain.linearRampToValueAtTime(0, t + 14);
        f.connect(g).connect(riverbero);
        note.forEach(function (n) {
            [-0.4, 0.4].forEach(function (scarto) {
                const osc = o.createOscillator();
                osc.type = 'triangle';
                osc.frequency.value = hz(n) + scarto;
                osc.connect(f);
                osc.start(t);
                osc.stop(t + 14);
            });
        });
    }

    // Corda pizzicata (Karplus-Strong).
    function corda(o, f, caso) {
        const n = Math.floor(3.2 * FREQUENZA);
        const b = o.createBuffer(1, n, FREQUENZA);
        const d = b.getChannelData(0);
        const periodo = Math.round(FREQUENZA / f);
        let prima = 0;
        for (let i = 0; i < periodo; i++) { prima += 0.5 * ((caso() * 2 - 1) - prima); d[i] = prima; }
        for (let i = periodo; i < n; i++)
            d[i] = 0.9965 * 0.5 * (d[i - periodo] + d[Math.max(0, i - periodo - 1)]);
        for (let i = 0; i < 30; i++) d[i] *= i / 30;
        for (let i = 0; i < 2000; i++) d[n - 1 - i] *= i / 2000;
        return b;
    }

    function flauto(o, uscita, riverbero, t, f, durata, caso) {
        const g = o.createGain();
        g.gain.setValueAtTime(0, t);
        g.gain.linearRampToValueAtTime(0.035, t + 0.35);
        g.gain.setValueAtTime(0.035, t + durata - 0.5);
        g.gain.linearRampToValueAtTime(0, t + durata + 0.3);
        const p = panorama(o, 0.4);
        g.connect(p);
        p.connect(riverbero);
        const diretto = o.createGain();
        diretto.gain.value = 0.4;
        p.connect(diretto).connect(uscita);

        const vibrato = o.createOscillator();
        const profondita = o.createGain();
        vibrato.frequency.value = 4.6;
        profondita.gain.setValueAtTime(0, t);
        profondita.gain.linearRampToValueAtTime(f * 0.007, t + Math.min(1.5, durata));
        vibrato.connect(profondita);
        [[1, 1], [2, .18], [3, .06]].forEach(function (a) {
            const osc = o.createOscillator();
            const l = o.createGain();
            osc.frequency.value = f * a[0];
            l.gain.value = a[1];
            profondita.connect(osc.frequency);
            osc.connect(l).connect(g);
            osc.start(t);
            osc.stop(t + durata + 0.4);
        });
        vibrato.start(t);
        vibrato.stop(t + durata + 0.4);

        const n = Math.floor((durata + 0.4) * FREQUENZA);
        const b = o.createBuffer(1, n, FREQUENZA);
        const d = b.getChannelData(0);
        for (let i = 0; i < n; i++) d[i] = (caso() * 2 - 1) * 0.12;
        const fiato = o.createBufferSource();
        const banda = o.createBiquadFilter();
        banda.type = 'bandpass';
        banda.frequency.value = f * 2;
        fiato.buffer = b;
        fiato.connect(banda).connect(g);
        fiato.start(t);
    }

    function tamburo(o, uscita, riverbero, t, forza) {
        const osc = o.createOscillator();
        const g = o.createGain();
        osc.frequency.setValueAtTime(115, t);
        osc.frequency.exponentialRampToValueAtTime(52, t + 0.18);
        g.gain.setValueAtTime(0.0001, t);
        g.gain.exponentialRampToValueAtTime(0.16 * forza, t + 0.012);
        g.gain.exponentialRampToValueAtTime(0.0001, t + 0.9);
        osc.connect(g);
        g.connect(uscita);
        g.connect(riverbero);
        osc.start(t);
        osc.stop(t + 1);
    }

    // --- Suoni del villaggio e del bosco ------------------------------------

    // Grilli sotto tutta la notte; gufi, ululati e campane lontane a caso. I
    // momenti li decide solo il caso, mai la partita: un gufo che canta non
    // vuol dire nulla su chi è sveglio.
    const SUONI = {
        grilli: { durata: 12, forza: 0.05, suona: grilli },
        gufo: { durata: 6, forza: 0.16, suona: gufo },
        civetta: { durata: 5, forza: 0.1, suona: civetta },
        ululato: { durata: 9, forza: 0.16, suona: function (o, u, c) { ululato(o, u, 0.1, 330, 4.2, c); } },
        branco: {
            durata: 13, forza: 0.17, suona: function (o, u, c) {
                ululato(o, u, 0.1, 310, 4.4, c);
                ululato(o, u, 2.6, 392, 3.6, c);
                ululato(o, u, 4.9, 262, 4.2, c);
            }
        },
        campana: { durata: 9, forza: 0.14, suona: function (o, u) { rintocco(o, u, 0.02, 1); } },
        rintocchi: {
            durata: 16, forza: 0.24, suona: function (o, u) {
                [0.02, 3.1, 6.2].forEach(function (t) { rintocco(o, u, t, 1); });
            }
        },
        uccelli: { durata: 5, forza: 0.05, suona: uccelli }
    };
    const DI_NOTTE = ['gufo', 'gufo', 'civetta', 'ululato', 'branco', 'campana'];
    const DI_GIORNO = ['uccelli', 'uccelli', 'uccelli', 'campana'];

    async function avviaSuoni() {
        const mio = ctx;
        for (const nome of Object.keys(SUONI)) {
            try { suoni[nome] = await rendi(SUONI[nome]); } catch (e) { console.warn('Suono non disponibile:', nome, e); }
            if (ctx !== mio) return;
        }
        cambiaScena();
    }

    // Ogni suono si calcola una volta sola, già con l'eco del bosco.
    async function rendi(suono) {
        const Offline = window.OfflineAudioContext || window.webkitOfflineAudioContext;
        const o = new Offline(2, suono.durata * FREQUENZA, FREQUENZA);
        const caso = semeCasuale(1492);
        const entrata = o.createGain();
        const lontano = o.createConvolver();
        lontano.buffer = eco(o, caso);
        const diretto = o.createGain();
        diretto.gain.value = 0.5;
        entrata.connect(diretto).connect(o.destination);
        // I grilli stanno tutt'intorno: con l'eco diventerebbero un fruscio.
        if (suono !== SUONI.grilli) entrata.connect(lontano).connect(o.destination);
        suono.suona(o, entrata, caso);
        const b = await renderizza(o);

        let picco = 0;
        for (let c = 0; c < 2; c++) for (const x of b.getChannelData(c)) picco = Math.max(picco, Math.abs(x));
        for (let c = 0; c < 2; c++) {
            const d = b.getChannelData(c);
            const sfuma = suono === SUONI.grilli ? 0 : FREQUENZA / 2;
            for (let i = 0; i < d.length; i++) d[i] *= Math.min(1, (d.length - 1 - i) / (sfuma || 1)) / (picco || 1);
        }
        return b;
    }

    function scena(diNotte) {
        notte = diNotte;
        cambiaScena();
    }

    function cambiaScena() {
        if (!ctx || notte === null || notte === scenaSuonata || !suoni.rintocchi) return;
        scenaSuonata = notte;
        clearTimeout(suoniTimer);
        if (tappeto) {
            const vecchio = tappeto;
            tappeto = null;
            vecchio.volume.gain.setTargetAtTime(0, ctx.currentTime, 1.5);
            vecchio.sorgenti.forEach(function (s) { s.stop(ctx.currentTime + 8); });
        }

        // La campana segna il vespro e il mattino.
        suona('rintocchi', 0);
        if (notte) stendiGrilli();
        prossimoSuono();
    }

    function stendiGrilli() {
        if (!suoni.grilli) return;
        const volume = ctx.createGain();
        volume.gain.value = 0;
        volume.gain.setTargetAtTime(SUONI.grilli.forza, ctx.currentTime + 1, 4);
        volume.connect(uscitaSuoni);
        // Due prati a velocità diverse: insieme non si ripetono mai uguali.
        const sorgenti = [[-0.6, 1, 0], [0.6, 0.93, 5]].map(function (v) {
            const s = ctx.createBufferSource();
            s.buffer = suoni.grilli;
            s.loop = true;
            s.playbackRate.value = v[1];
            s.connect(panorama(ctx, v[0])).connect(volume);
            s.start(0, v[2]);
            return s;
        });
        tappeto = { volume: volume, sorgenti: sorgenti };
    }

    function prossimoSuono() {
        clearTimeout(suoniTimer);
        const attesa = notte ? 12 + Math.random() * 20 : 20 + Math.random() * 30;
        suoniTimer = setTimeout(function () {
            if (!ctx) return;
            const scelte = (notte ? DI_NOTTE : DI_GIORNO).filter(function (n) { return n !== ultimoSuono; });
            ultimoSuono = scelte[Math.floor(Math.random() * scelte.length)];
            suona(ultimoSuono, Math.random() * 1.6 - 0.8);
            prossimoSuono();
        }, attesa * 1000);
    }

    // Mai due volte identico: cambiano altezza, distanza e provenienza.
    function suona(nome, lato) {
        if (!suoni[nome]) return;
        const s = ctx.createBufferSource();
        const g = ctx.createGain();
        s.buffer = suoni[nome];
        s.playbackRate.value = lato ? 0.93 + Math.random() * 0.14 : 1;
        g.gain.value = SUONI[nome].forza * (lato ? 0.55 + Math.random() * 0.45 : 1);
        s.connect(g).connect(panorama(ctx, lato)).connect(uscitaSuoni);
        s.start();
    }

    function nota(o, uscita, t, durata, curva, forza, armoniche) {
        const g = o.createGain();
        g.gain.setValueAtTime(0, t);
        g.gain.linearRampToValueAtTime(forza, t + durata * 0.25);
        g.gain.setValueAtTime(forza, t + durata * 0.6);
        g.gain.linearRampToValueAtTime(0, t + durata);
        g.connect(uscita);
        armoniche.forEach(function (a, i) {
            const osc = o.createOscillator();
            const l = o.createGain();
            l.gain.value = a;
            osc.frequency.setValueCurveAtTime(Float32Array.from(curva, function (f) { return f * (i + 1); }), t, durata);
            osc.connect(l).connect(g);
            osc.start(t);
            osc.stop(t + durata);
        });
    }

    function grilli(o, uscita, caso) {
        const n = SUONI.grilli.durata * FREQUENZA;
        const b = o.createBuffer(2, n, FREQUENZA);
        // [altezza, secondi tra i versi, sillabe, forza, canale più vicino]
        [[4300, 0.75, 4, 1, 0], [4650, 1, 3, 0.7, 1], [3950, 1.2, 5, 0.5, 0], [4480, 0.6, 3, 0.35, 1]].forEach(function (v) {
            for (let t = caso() * 0.4; t < SUONI.grilli.durata - 0.4; t += v[1] * (0.94 + caso() * 0.12)) {
                if (caso() < 0.12) continue;
                for (let k = 0; k < v[2]; k++) {
                    const da = Math.floor((t + k * 0.04) * FREQUENZA);
                    const lungo = Math.floor(0.024 * FREQUENZA);
                    for (let i = 0; i < lungo; i++) {
                        const x = Math.sin(2 * Math.PI * v[0] * i / FREQUENZA) * Math.pow(Math.sin(Math.PI * i / lungo), 2) * v[3];
                        b.getChannelData(v[4])[da + i] += x;
                        b.getChannelData(1 - v[4])[da + i] += x * 0.4;
                    }
                }
            }
        });
        const s = o.createBufferSource();
        s.buffer = b;
        s.connect(uscita);
        s.start();
    }

    function gufo(o, uscita) {
        [[0.1, 0.32, 0.7], [0.62, 0.18, 0.5], [0.86, 0.6, 1], [1.8, 0.34, 0.7], [2.35, 0.42, 0.6]].forEach(function (v) {
            nota(o, uscita, v[0], v[1], [335, 372, 368, 340], v[2], [1, 0.12, 0.05]);
        });
    }

    function civetta(o, uscita) {
        [[0.1, 0.35], [1.1, 0.35], [2.1, 0.5]].forEach(function (v) {
            nota(o, uscita, v[0], v[1], [880, 1010, 1120, 1040], 1, [1, 0.08]);
        });
    }

    function ululato(o, uscita, t, f, durata, caso) {
        const curva = [];
        for (let i = 0; i < 160; i++) {
            const x = i / 159;
            // Sale in fretta, resta sospeso con un tremito, poi si spegne calando.
            const sale = 0.62 + 0.38 * Math.sin(Math.PI / 2 * Math.min(1, x / 0.22));
            const cala = x > 0.7 ? 1 - 0.32 * Math.pow((x - 0.7) / 0.3, 1.6) : 1;
            const tremito = 1 + 0.012 * Math.sin(2 * Math.PI * 5.2 * x * durata) * Math.min(1, x * 2);
            curva.push(f * 1.35 * sale * cala * tremito * (1 + 0.004 * (caso() - 0.5)));
        }
        nota(o, uscita, t, durata, curva, 0.8, [1, 0.34, 0.12, 0.05]);
    }

    // Una campana di bronzo: parziali non armoniche che si spengono a velocità diverse.
    function rintocco(o, uscita, t, forza) {
        const f = 247;
        [[0.5, 0.3, 7], [1, 0.8, 5.5], [1.19, 0.6, 4.5], [1.5, 0.3, 3.5], [2, 0.65, 3], [2.52, 0.25, 1.8],
         [2.66, 0.2, 1.6], [3.01, 0.2, 1.2], [4.17, 0.15, 0.8], [5.43, 0.1, 0.4]].forEach(function (p) {
            const osc = o.createOscillator();
            const g = o.createGain();
            osc.frequency.value = f * p[0];
            g.gain.setValueAtTime(0, t);
            g.gain.linearRampToValueAtTime(p[1] * forza, t + 0.006);
            g.gain.setTargetAtTime(0, t + 0.006, p[2] / 4);
            osc.connect(g).connect(uscita);
            osc.start(t);
        });
    }

    function uccelli(o, uscita, caso) {
        for (let t = 0.1; t < 2.6; t += 0.14 + caso() * 0.32) {
            const f = 2300 + caso() * 1500;
            nota(o, uscita, t, 0.07 + caso() * 0.1, [f, f * (0.85 + caso() * 0.4), f * 0.95], 0.4 + caso() * 0.6, [1]);
        }
    }

    // --- Comandi dalla pagina -----------------------------------------------

    return {
        avvia: avvia,
        ferma: ferma,
        parla: parla,
        scena: scena,
        prova: function () { return pronuncia('Avvicinatevi al fuoco. La notte sta per scendere sul villaggio, e qualcuno, tra voi, non dorme.'); },
        impostaVoce: function (nome) { impostazioni.voce = nome; salva(); },
        impostaVolumeVoce: function (v) { impostazioni.volumeVoce = v; salva(); },
        impostaVolumeMusica: function (v) { impostazioni.volumeMusica = v; salva(); regolaMusica(); },
        impostaVolumeSuoni: function (v) { impostazioni.volumeSuoni = v; salva(); regolaMusica(); },
        _suoni: async function () {
            const resi = {};
            for (const nome of Object.keys(SUONI)) resi[nome] = await rendi(SUONI[nome]);
            return resi;
        },
        _componi: async function () { ctx = ctx || new AudioContext(); return componi(); }
    };
})();

// Goes into every page the in-game browser opens, and into every frame of it, before the page's own scripts.
//
// The game talks to the page itself, the "hub", with __motd.*(), and hears back through Unity.call(). A video that
// a page shows from another site lives in a frame, out of the game's reach, so the copies of this script in the
// frames report to the hub and take its orders: messages with a __motd in them, which the pages' own scripts never see.
(function () {
    'use strict';
    if (window.__motd) return;
    const hub = window === window.top;
    const say = text => { if (hub && window.Unity) window.Unity.call(text); };
    const attempt = work => { try { return work(); } catch (_) { } };

    // ---- how loud ------------------------------------------------------------------------------------------------
    // The game has one volume for the page. In the browser the page's own controls work within it. On the screens in
    // the world they don't count, unless we have set them ourselves ("own"): YouTube also uses them to make all videos
    // equally loud. Silent until the game has spoken: a video must not start at full volume.
    let volume = 0, world = false, own = false, hush = false, stays = false;
    const loudness = Object.getOwnPropertyDescriptor(HTMLMediaElement.prototype, 'volume');
    const asked = new WeakMap(), routed = new WeakSet(), known = new Set(), outputs = new Set();
    const each = (refs, work) => refs.forEach(ref => { const it = ref.deref(); if (it) work(it); else refs.delete(ref); });
    const level = () => hush ? 0 : volume;
    const adjust = m => loudness.set.call(m, (world && !own ? 1 : asked.has(m) ? asked.get(m) : 1) * (routed.has(m) ? 1 : level()));
    function meet(m) {
        if (!m.__motdKnown) { Object.defineProperty(m, '__motdKnown', { value: true }); known.add(new WeakRef(m)); }
        adjust(m);
    }
    Object.defineProperty(HTMLMediaElement.prototype, 'volume', {
        configurable: true, enumerable: true,
        get() { return asked.has(this) ? asked.get(this) : 1; },
        set(v) { v = Number(v); if (!(v >= 0 && v <= 1)) { loudness.set.call(this, v); return; } asked.set(this, v); meet(this); },
    });
    const play = HTMLMediaElement.prototype.play;
    HTMLMediaElement.prototype.play = function () { meet(this); return play.apply(this, arguments); };
    for (const event of ['loadstart', 'play', 'playing'])
        document.addEventListener(event, e => { if (e.target instanceof HTMLMediaElement) meet(e.target); }, true);
    // Steam's browser only lets us in when the page is already there.
    document.querySelectorAll('video,audio').forEach(meet);
    // Games and some players make their sound without such an element.
    attempt(() => {
        const destination = Object.getOwnPropertyDescriptor(BaseAudioContext.prototype, 'destination'), gains = new WeakMap();
        Object.defineProperty(BaseAudioContext.prototype, 'destination', {
            configurable: true, enumerable: true,
            get() {
                const end = destination.get.call(this);
                if (!(this instanceof AudioContext)) return end;
                let gain = gains.get(this);
                if (!gain) {
                    gain = this.createGain();
                    gain.gain.value = level();
                    gain.connect(end);
                    Object.defineProperty(gain, 'maxChannelCount', { get: () => end.maxChannelCount });
                    gains.set(this, gain);
                    outputs.add(new WeakRef(gain));
                }
                return gain;
            },
        });
        const source = AudioContext.prototype.createMediaElementSource;
        AudioContext.prototype.createMediaElementSource = function (m) { routed.add(m); meet(m); return source.apply(this, arguments); };
    });
    function adjustAll() {
        each(known, adjust);
        each(outputs, gain => attempt(() => { gain.gain.value = level(); }));
    }

    // ---- how fast ------------------------------------------------------------------------------------------------
    // To hold a video, and to bring it back to the others, we change its speed. The page and its player don't get
    // to know: some undo it. Holding it this way is also better than a pause, from which some take seconds to return.
    const speed = Object.getOwnPropertyDescriptor(HTMLMediaElement.prototype, 'playbackRate'), paced = new WeakMap();
    Object.defineProperty(HTMLMediaElement.prototype, 'playbackRate', {
        configurable: true, enumerable: true,
        get() { return paced.has(this) ? paced.get(this) : speed.get.call(this); },
        set(v) { if (paced.has(this) && v >= 0) paced.set(this, Number(v)); else speed.set.call(this, v); },
    });
    window.addEventListener('ratechange', e => { if (paced.has(e.target)) e.stopImmediatePropagation(); }, true);
    function pacing(m, rate) {
        if (!paced.has(m)) paced.set(m, speed.get.call(m));
        const own = paced.get(m);
        if (rate === 1) paced.delete(m);
        attempt(() => speed.set.call(m, own * rate));
    }

    // ---- how often it is drawn -----------------------------------------------------------------------------------
    // With nothing in the queue the screens show the server's page, which mostly stands still. One small thing on it
    // that moves without end has all of it drawn at the rate of the player's monitor, and that takes ten times what a
    // film does. Across the rink nobody can tell, so there it moves in steps.
    const Step = 50, Settled = 3000;                // milliseconds
    const loops = new Map(), due = new Map();       // endless animations, and what scripts want to do for the next picture
    const nextFrame = window.requestAnimationFrame, noFrame = window.cancelAnimationFrame;
    let calm = 0, settling = 0, searched = 0, number = 0;
    function slow(on) {
        if (on === !!calm) return;
        if (on) {
            window.requestAnimationFrame = work => { due.set(--number, work); return number; };
            window.cancelAnimationFrame = id => { if (!due.delete(id)) noFrame.call(window, id); };
            calm = setInterval(step, Step);
            return;
        }
        calm = clearInterval(calm);
        window.requestAnimationFrame = nextFrame;
        window.cancelAnimationFrame = noFrame;
        loops.forEach((_, a) => attempt(() => { if (a.playState === 'paused') a.play(); }));
        loops.clear();
        due.forEach(work => nextFrame.call(window, work));
        due.clear();
    }
    function step() {
        const now = performance.now();
        if (now - searched > 1000) {
            searched = now;
            for (const a of document.getAnimations()) attempt(() => {
                if (loops.has(a) || a.playState !== 'running' || a.timeline !== document.timeline || a.effect.getComputedTiming().iterations !== Infinity) return;
                a.pause();
                loops.set(a, now);
            });
        }
        loops.forEach((at, a) => {
            if (a.playState !== 'paused') { loops.delete(a); return; }      // it is gone, or the page has started it anew
            a.currentTime += (now - at) * a.playbackRate;
            loops.set(a, now);
        });
        if (due.size) nextFrame.call(window, time => {
            const works = [...due.values()];
            due.clear();
            works.forEach(work => { try { work(time); } catch (e) { reportError(e); } });
        });
    }

    // ---- what the page looks like --------------------------------------------------------------------------------
    // A list to choose from opens a window of its own, which the game can't show. This kind stays in the page.
    // The rest is what an ad blocker does as well, for when it isn't there.
    const looks = `select,::picker(select){appearance:base-select!important}
        .ytp-ad-module,.ytp-ad-overlay-container,.video-ads,.ytd-promoted-sparkles-web-renderer,.ytd-display-ad-renderer,.ytd-companion-slot-renderer,
        .ytd-action-companion-ad-renderer,.ytd-in-feed-ad-layout-renderer,.ytp-ad-text,.ytp-ad-image,#player-ads,.ytd-merch-shelf-renderer,.ad-container,.ad-banner,
        [id^=google_ads],.adsbygoogle,[data-a-target=video-ad-countdown],[data-test-selector=sad-overlay],.stream-display-ad,.ad-slot,[data-testid=ad-slot]
        {display:none!important;visibility:hidden!important;height:0!important}`;
    // Nobody has a mouse in front of the screens in the world: nothing but the picture there. YouTube also puts up
    // subtitles by itself when it finds the sound low, and nobody could take them away again. Its player for
    // embedding has other things there, one of which is where to click for a pause. That one can stay unseen.
    const bare = `.ytp-caption-window-container,.ytp-chrome-top,.ytp-chrome-bottom,.ytp-gradient-top,.ytp-gradient-bottom,.ytp-watermark,.ytp-pause-overlay,.ytp-pause-overlay-container,.ytp-endscreen-content,
        .html5-endscreen,.ytp-ce-element,.ytp-cards-teaser,.ytp-cards-button,.ytp-paid-content-overlay,.iv-branding,.ytp-bezel-text-wrapper,.ytp-bezel,.ytp-doubletap-ui-legacy,
        .ytp-tooltip,.ytp-overlay-top-left,.ytp-overlay-top-right,.ytp-large-play-button,.ytp-cued-thumbnail-overlay,.ytp-player-content.ytp-iv-player-content,.ytp-suggested-action,.ytp-spinner,
        embedded-player-video-details,ytm-slim-metadata-button-renderer,.watch-on-youtube-button,.ytFullscreenVideoRecommendationsHost
        {display:none!important}
        .ytPlayerControlsContainerHost>ytm-custom-control{opacity:0!important}`;
    // The whole of YouTube's page is the player there.
    const wide = `html,body{overflow:hidden!important;background:#000!important;margin:0!important;padding:0!important}
        #masthead-container,tp-yt-app-header-layout,ytd-mini-guide-renderer,#secondary,ytd-watch-metadata,#below-the-fold,ytd-comments,ytd-item-section-renderer,tp-yt-paper-dialog,ytd-popup-container{display:none!important}
        ytd-watch-flexy #primary{max-width:100%!important;margin:0!important;padding:0!important}
        #ytd-player,#movie_player{position:fixed!important;inset:0!important;width:100vw!important;height:100vh!important;max-height:none!important;z-index:9999!important}
        #movie_player .html5-video-container{position:absolute!important;inset:0!important;width:100%!important;height:100%!important;transform:none!important}
        #movie_player video{position:absolute!important;inset:0!important;width:100%!important;height:100%!important;max-width:none!important;max-height:none!important;margin:0!important;transform:none!important;object-fit:contain!important}`;
    const youtube = /(^|\.)youtube(-nocookie)?\.com$/.test(location.hostname);
    const styled = new Set();
    function style(name, text) {
        if (styled.has(name)) return;
        styled.add(name);
        const sheet = new CSSStyleSheet();
        sheet.replaceSync(text);
        document.adoptedStyleSheets = [...document.adoptedStyleSheets, sheet];
    }
    style('looks', looks);

    // For a game that has got no picture for a while and wonders whether that is because there is nothing new to see: a
    // dot that nobody notices, a little darker or lighter every time.
    let dot = null, dark = false;
    function draw() {
        if (!dot) {
            dot = document.createElement('motd-dot');
            dot.style.cssText = 'all:initial;position:fixed;left:0;top:0;width:1px;height:1px;z-index:2147483647;pointer-events:none';
        }
        if (!dot.isConnected) document.documentElement.append(dot);
        dot.style.backgroundColor = (dark = !dark) ? 'rgba(0,0,0,.02)' : 'rgba(0,0,0,.01)';
    }

    // ---- where links lead ----------------------------------------------------------------------------------------
    // Whoever watches in the browser can click on things. On the stage nothing may lead away from it.
    const open = window.open;
    window.open = function () { return stays ? null : open.apply(this, arguments); };
    for (const event of ['click', 'auxclick'])
        window.addEventListener(event, e => { if (stays && e.composedPath().some(n => n instanceof Element && n.matches('a[href],area[href]'))) e.preventDefault(); }, true);

    if (youtube) setInterval(() => {
        const skip = document.querySelector('.ytp-ad-skip-button,.ytp-ad-skip-button-modern,.ytp-skip-ad-button');
        if (skip) skip.click();
        const player = document.querySelector('.ad-showing'), v = player && player.querySelector('video');
        if (v && isFinite(v.duration)) { v.currentTime = v.duration; v.playbackRate = 16; }
        // Its own idea of what comes next. In here that is the queue's business.
        const next = (world || show) && document.querySelector('.ytp-autonav-toggle-button[aria-checked=true]');
        if (next) next.click();
    }, 300);

    // ---- this frame's video --------------------------------------------------------------------------------------
    function video() {
        let best = null, most = -1;
        const weigh = v => {
            const r = v.getBoundingClientRect(), size = r.width * r.height * (v.readyState > 0 ? 4 : 1);
            if (size > most) { best = v; most = size; }
        };
        const player = youtube && document.querySelector('#movie_player,.html5-video-player');   // and not one of the previews beside it
        (player || document).querySelectorAll('video').forEach(weigh);
        if (!best) each(known, m => { if (m.isConnected || !m.paused) weigh(m); });
        return best;
    }
    function look() {
        const v = video();
        if (!v) return null;
        const r = v.getBoundingClientRect(), tube = youtube && document.getElementById('movie_player');
        const live = v.duration === Infinity || !!(tube && attempt(() => tube.getVideoData().isLive));
        return {
            at: Date.now(), time: v.currentTime, length: !live && v.duration > 0 ? v.duration : 0, live, paused: v.paused, muted: v.muted, over: v.ended, rate: speed.get.call(v),
            holds: speed.get.call(v) === 0, plays: !v.paused && !v.ended && !v.seeking && v.readyState > 2, error: v.error ? v.error.code : 0, size: r.width * r.height,
            ad: !!document.querySelector('.ad-showing,.ad-interrupting') || v.playbackRate > 3,
        };
    }
    function order(what, value) {
        const v = video();
        if (!v) return;
        if (what === 'play') attempt(() => { v.muted = false; const p = v.play(); if (p) p.catch(() => { }); });
        else if (what === 'hold') pacing(v, 0);
        else if (what === 'go') { pacing(v, 1); if (v.paused) order('play'); }
        else if (what === 'unmute') {
            v.muted = false;
            // Not allowed to be heard, for want of a click: it has stopped instead. Better silent than not at all.
            if (v.paused) { v.muted = true; order('go'); }
        }
        else if (what === 'seek') v.currentTime = value;
        else if (what === 'rate') pacing(v, value);
    }

    // What a site puts in the video's place when it won't show it: gone, private, for subscribers, for grown-ups,
    // not live.
    // YouTube's first one is there but empty with a video that plays, and in one of its layouts nobody gets to see it.
    const twitch = /(^|\.)twitch\.tv$/.test(location.hostname);
    const notices = youtube ? 'yt-playability-error-supported-renderers:not([hidden]),.ytp-error,[class*=interstitialViewModel]' : twitch ? '[data-a-target="player-overlay-content-gate"]' : '';
    function excuse() {
        if (location.hostname === 'player.kick.com') return location.pathname.endsWith('/offline') ? 'offline' : '';
        if (hub && twitch && document.querySelector('.offline-embeds')) return 'offline';       // on the stage their player says so itself
        const says = notices && [...document.querySelectorAll(notices)].some(e => e.innerText.trim() && (e.localName.startsWith('yt-') || e.getBoundingClientRect().height > 50));
        return says ? youtube ? 'youtube' : 'twitch' : '';
    }

    // ---- hub and frames ------------------------------------------------------------------------------------------
    const frames = new Map();       // the hub's: each frame's window, and how its video was doing last
    let watching = false, watch = 0, attended = false;
    function set(to) {
        if ('world' in to) world = to.world;
        if ('volume' in to) volume = to.volume;
        if ('own' in to) own = to.own;
        if ('hush' in to) hush = to.hush;
        if ('stays' in to) stays = to.stays;
        if ('attended' in to) attended = to.attended;
        if ('calm' in to) slow(to.calm);
        adjustAll();
        if (world && youtube) { style('bare', bare); if (hub && location.pathname === '/watch') style('wide', wide); }
        if (to.watch && !watching) {
            watching = true;
            const report = () => {
                const now = look(), no = excuse();
                if (now || no || watch) window.top.postMessage({ __motd: 'video', video: now, excuse: no }, '*');
                watch = now || no ? 1 : 0;
            };
            if (!hub) {
                setInterval(report, 250);
                for (const event of ['playing', 'pause', 'ended', 'seeked', 'error']) document.addEventListener(event, report, true);
            }
        }
        if (!hub) return;
        frames.forEach((_, frame) => post(frame, Object.assign({ __motd: 'set' }, to)));
        if ('world' in to || 'attended' in to) settle();
    }
    // Whoever has it in front of them in the browser, or a video on it, gets every picture.
    function settle() {
        clearTimeout(settling);
        if (calm) set({ calm: false });
        if (world && !attended && !show) settling = setTimeout(() => set({ calm: true }), Settled);
    }
    const post = (frame, message) => attempt(() => { if (frame.closed) frames.delete(frame); else frame.postMessage(message, '*'); });
    window.addEventListener('message', e => {
        const m = e.data;
        if (!m || typeof m !== 'object' || typeof m.__motd !== 'string') return;
        e.stopImmediatePropagation();
        if (hub) {
            if (!e.source || e.source === window) return;
            if (m.__motd === 'here') { frames.set(e.source, {}); post(e.source, { __motd: 'set', world, volume, own, hush, stays, watch: watching, calm: !!calm }); }
            else if (m.__motd === 'video' && frames.has(e.source)) frames.set(e.source, m);
        }
        else if (e.source === window.top) {
            if (m.__motd === 'set') set(m);
            else if (m.__motd === 'order') order(m.what, m.value);
        }
    }, true);
    if (!hub) window.top.postMessage({ __motd: 'here' }, '*');

    // The video of the page, wherever in it that is: what a player has to be able to do for the show below.
    const anyVideo = {
        frame: null,        // null: the hub's own
        look() {
            let best = look(), from = null;
            frames.forEach(({ video }, frame) => {
                if (frame.closed) frames.delete(frame);
                else if (video && Date.now() - video.at < 5000 && (!best || video.size > best.size)) { best = video; from = frame; }
            });
            this.frame = from;
            return best && best.plays ? Object.assign({}, best, { time: best.time + (Date.now() - best.at) / 1000 * best.rate }) : best;
        },
        order(what, value) { if (this.frame) post(this.frame, { __motd: 'order', what, value }); else order(what, value); },
    };

    // ---- the show ------------------------------------------------------------------------------------------------
    // One item of the queue. Everybody has a page of their own, so they have to be kept together: the server says
    // how far on the item is, and the show gets its player there.
    //
    // First it plays up to its first picture and waits ("ready"); the server starts its clock when most have got
    // that far. After that a player that is a little off runs a little faster or slower, and one that is far off
    // jumps. A live stream is always where it is.
    const Near = 0.12, Far = 1.6, FarLoose = 5;     // seconds off the clock
    const Patience = 15000;                         // for the server to start its clock
    const Gone = 20000, Stuck = 60000;              // a video that has left the page, a stream that has stopped
    const Sorry = 2500;                             // a site that says it won't show the video, and stays with that
    let show = null;
    const saysNo = () => [...frames.values()].reduce((no, frame) => no || frame.excuse || '', excuse());

    function begin(what) {
        end();
        const now = performance.now();
        show = Object.assign({ item: 0, base: 0, at: 0, hold: false, loose: false, live: false, player: anyVideo }, what, {
            ready: 0, waits: false, held: false, from: 0, begun: false, over: false, clock: null, seen: now, played: now,
            calm: 0, asked: now, jumped: -1e9, jumps: 0, judge: false, lead: 0.4, rate: 1, length: 0, title: '', fine: now,
        });
        if (show.at > 0) show.clock = { at: now, seconds: show.at };
        settle();
        set({ watch: true, hush: show.hold });
        show.timer = setInterval(run, 200);
    }
    function end() {
        if (!show) return;
        clearInterval(show.timer);
        show = null;
        set({ hush: false });
        settle();
    }
    function over(s) {
        if (s.over) return;
        s.over = true;
        say('ended:' + s.item);
        if (s.onOver) s.onOver();
    }
    // Where the item is by the server's clock, in seconds. Below 0: it begins that much later.
    const wanted = () => show.clock ? show.clock.seconds + (performance.now() - show.clock.at) / 1000 : null;

    function run() {
        const s = show, now = performance.now();
        if (!s || s.over) return;
        const v = s.player.look();
        if (v) s.seen = now;
        if (s.begun && now - s.seen > Gone) over(s);
        const no = s.ready || v && v.plays ? '' : saysNo();
        if (!no) s.fine = now;
        else if (now - s.fine > Sorry) { s.fine = Infinity; say('refused:' + s.item + ':' + no); return; }
        if (!v) return;
        const live = s.live || v.live;
        if (v.title && v.title !== s.title) say('title:' + s.item + ':' + (s.title = v.title));
        if (v.ad) return;
        if (v.plays) s.played = now;
        if (s.ready && (v.over || !live && v.length > 0 && v.paused && v.time > v.length - 0.4 || live && s.begun && now - s.played > Stuck)) { over(s); return; }

        // Nobody can press anything on a screen in the world. Whoever watches in the browser can stop the video, but
        // it doesn't stay like that afterwards.
        if (now - s.asked > 2500 && (v.muted || !v.plays && (!s.ready || s.begun && v.paused && !attended))) { s.asked = now; s.player.order(v.muted ? 'unmute' : 'go'); }

        if (!s.ready) {
            if (!v.plays || !(v.time > 0)) return;
            s.ready = now;
            say('ready:' + s.item);
            if (s.onReady) s.onReady();
            // A page that starts by itself does as it pleases, also in the middle of a video.
            if (!s.base && !s.at && s.player === anyVideo && v.time > 3) s.base = v.time;
            const due = wanted();
            if (!live && s.hold && !(due > 0)) {
                s.waits = true;
                s.player.order('hold');
                if (Math.abs(v.time - s.base) > 0.4) s.player.order('seek', s.base);
            }
            // Somebody who comes later is a little ahead of the others at first, and lets them catch up.
            else if (!live && due !== null && v.time - s.base - due > Near) {
                s.waits = true;
                s.from = v.time - s.base;
                s.player.order('hold');
            }
            s.held = s.waits;
        }
        // How long it goes on from where it begins. It may grow: the recording of a stream that is still on.
        if (!live && v.length > 0 && Math.abs(v.length - s.length) > 1) say('length:' + s.item + ':' + Math.max(0, (s.length = v.length) - s.base).toFixed(1));
        if (s.held) { s.held = false; return; }      // the order is on its way
        if (s.waits) {
            const due = wanted();
            if (v.holds && s.from) s.from = v.time - s.base;
            if (due === null ? now - s.ready < Patience : due < s.from) {
                if (!v.holds) s.player.order('hold');
                else if (due !== null) setTimeout(run, (s.from - due) * 1000 + 1);       // to the moment
                return;
            }
            s.waits = false;
            s.calm = now + 700;
            s.player.order('go');
        }
        if (!s.begun) {
            if (!v.plays || v.holds) return;
            s.begun = true;
            set({ hush: false });
            say('began:' + s.item);
            if (s.onBegan) s.onBegan();
        }
        if (live || !s.clock || !v.plays || v.holds || now < s.calm) return;

        const due = wanted(), off = due - (v.time - s.base);      // above 0: we are behind
        if (s.length && s.base + due > s.length) return;
        if (s.judge) {
            // How long jumping takes on this PC: next time it lands where the others are by then.
            s.judge = false;
            s.lead = Math.min(4, Math.max(0, s.lead + off));
        }
        if (s.loose ? off > FarLoose : Math.abs(off) > Far) {
            // Somebody whose connection can't keep up must not spend the evening jumping.
            if (now - s.jumped > 60000) s.jumps = 0;
            if (now - s.jumped < (s.loose ? 30000 : 6000 * 2 ** Math.min(s.jumps, 4))) return;
            s.jumped = now;
            s.jumps++;
            s.calm = now + 3000;
            s.judge = !s.loose;
            pace(1);
            s.player.order('seek', Math.max(0, s.base + wanted() + s.lead));
        }
        else if (!s.loose && Math.abs(off) > Near) pace(off > 0 ? 1.05 : 0.95, v);
        else if (Math.abs(off) < Near / 3 || off > 0 !== s.rate > 1) pace(1, v);
    }
    function pace(rate, v) {
        if (show.rate === rate && !(v && Math.abs(v.rate - rate) > 0.02)) return;
        show.rate = rate;
        show.player.order('rate', rate);
    }

    const api = {
        set, begin, end, anyVideo, draw,
        // From the server: the item is that far on, in seconds. Loose: from an old one, which only knows whole seconds.
        clock(item, seconds, loose) {
            if (!show || show.item !== item) return;
            show.clock = { at: performance.now(), seconds };
            show.loose = !!loose;
            run();
        },
        // Back to where it began, for when it has been playing behind a curtain. Not from far, the clock would call it back.
        fromTheTop(item) {
            if (!show || show.item !== item || show.clock && !show.loose) return;
            const v = show.player.look(), on = v ? v.time - show.base : 0;
            if (v && !v.live && on > 0.25 && on < 4.5) show.player.order('seek', show.base);
        },
        // How far behind the clock the video is, in seconds. For tests.
        off() { const v = show && show.clock && show.player.look(); return v ? wanted() - (v.time - show.base) : null; },
    };
    Object.defineProperty(window, '__motd', { value: Object.freeze(api) });
    say('page:' + location.href);
    // On the way back a browser may take a page out again as it was, and the game has said other things since then.
    window.addEventListener('pageshow', e => { if (e.persisted) say('page:' + location.href); });
})();

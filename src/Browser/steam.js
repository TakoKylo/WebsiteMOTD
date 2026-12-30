// Goes into a page before page.js where the page is in Steam's browser. That one tells the game less than WebView2 does,
// so this makes up for it: a way for scripts to say something, sound without a click, no windows that nobody sees, and
// what any other browser has under a page.
(function () {
    'use strict';
    if (window.Unity) return;

    // The game hears of every change of the title, one by one. So whatever there is to say is the title for a moment.
    // Only plain letters come through everywhere.
    const send = text => { const title = document.title; document.title = '@motd:' + encodeURIComponent(text); document.title = title; };

    // A page may only be heard once somebody has clicked on it. The game does, on a glass in front of everything, so
    // that the page itself never knows. Clicks before the first picture don't count, hence more than one.
    // Whatever else there is to say waits for that: the game would start the video otherwise.
    const Tries = 25;
    const active = () => navigator.userActivation.hasBeenActive;
    let waiting = [], tries = 0, glass = null;
    window.Unity = { call(text) { if (waiting) waiting.push(text); else send(text); } };

    function done() {
        if (glass) glass.remove();
        glass = null;
        const all = waiting;
        waiting = null;
        all.forEach(send);
    }
    function touch() {
        if (!waiting) return;
        if (active() || tries++ >= Tries) { done(); return; }
        if (!glass && document.documentElement) {
            glass = document.createElement('div');
            glass.style.cssText = 'all:initial;position:fixed;inset:0;width:auto;height:auto;z-index:2147483647;background:transparent';
            document.documentElement.append(glass);
            // In front of dialogs too
            try { glass.popover = 'manual'; glass.showPopover(); } catch (_) { }
        }
        send('touch:');
        setTimeout(touch, 120);
    }
    for (const event of ['pointerdown', 'mousedown', 'pointerup', 'mouseup', 'click', 'focusin'])
        window.addEventListener(event, e => {
            if (!glass || e.target !== glass) return;
            e.stopImmediatePropagation();
            e.preventDefault();
            if (event === 'click' && active()) done();
        }, true);

    // A page without a background is white, or black if it is made for the dark. Here there is nothing behind it. The
    // game puts white there, but letters look thin that way. If the body has a background it covers everything, but
    // only as long as the root has none.
    const paper = new CSSStyleSheet();
    paper.replaceSync(':where(html){background:Canvas}');
    const bare = e => { const s = getComputedStyle(e); return s.backgroundImage === 'none' && /, 0\)$/.test(s.backgroundColor); };
    function lay() {
        const body = document.body, sheets = [...document.adoptedStyleSheets], at = sheets.indexOf(paper);
        if (!body) return;
        if (at < 0 && bare(document.documentElement) && bare(body)) document.adoptedStyleSheets = [...sheets, paper];
        else if (at >= 0 && !bare(body)) { sheets.splice(at, 1); document.adoptedStyleSheets = sheets; }
    }
    lay();
    document.addEventListener('DOMContentLoaded', lay);
    window.addEventListener('load', lay);
    setInterval(lay, 1000);

    // Steam mixes up the two numbers of a key, so where it is on the keyboard comes out wrong. Games go by that.
    const places = { 8: 'Backspace', 9: 'Tab', 13: 'Enter', 16: 'ShiftLeft', 17: 'ControlLeft', 18: 'AltLeft', 32: 'Space', 33: 'PageUp', 34: 'PageDown', 35: 'End', 36: 'Home', 37: 'ArrowLeft', 38: 'ArrowUp', 39: 'ArrowRight',
        40: 'ArrowDown', 45: 'Insert', 46: 'Delete', 106: 'NumpadMultiply', 107: 'NumpadAdd', 109: 'NumpadSubtract', 110: 'NumpadDecimal', 111: 'NumpadDivide', 186: 'Semicolon', 187: 'Equal', 188: 'Comma', 189: 'Minus',
        190: 'Period', 191: 'Slash', 192: 'Backquote', 219: 'BracketLeft', 220: 'Backslash', 221: 'BracketRight', 222: 'Quote', 226: 'IntlBackslash' };
    const place = key => key >= 65 && key <= 90 ? 'Key' + String.fromCharCode(key) : key >= 48 && key <= 57 ? 'Digit' + (key - 48) : key >= 96 && key <= 105 ? 'Numpad' + (key - 96) : places[key] || '';
    for (const event of ['keydown', 'keyup']) window.addEventListener(event, e => { if (e.isTrusted) Object.defineProperty(e, 'code', { value: place(e.keyCode) }); }, true);

    // Steam opens a new window where the game can't show it. So it is this one that goes there.
    const go = url => { try { location.href = new URL(url, document.baseURI).href; } catch (_) { } };
    window.open = function (url) { if (url) go(url); return null; };
    window.addEventListener('click', e => {
        if (e.defaultPrevented || e.button) return;
        const link = e.composedPath().find(n => n instanceof Element && n.matches('a[href],area[href]'));
        if (!link || !/^https?:$/.test(link.protocol)) return;
        if (!e.ctrlKey && !e.shiftKey && /^(|_self|_top|_parent)$/i.test(link.target)) return;
        e.preventDefault();
        go(link.href);
    });

    // Nobody sees what a page asks ("Really delete it?"), so the answer is no, as it is in Windows' browser. The game
    // itself tells Steam yes, which is meant for "Leave this page?".
    window.confirm = () => false;
    window.prompt = () => null;
    touch();
})();

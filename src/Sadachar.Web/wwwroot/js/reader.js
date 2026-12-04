/* Shared, accessible SpeechSynthesis controller for the student app and LMS pages. */
(function () {
    'use strict';

    const excluded = 'nav, header, footer, aside, button, input, select, textarea, script, style, template, video, audio, canvas, [hidden], [inert], [aria-hidden="true"], [role="navigation"], .skip-link, .dashboard-accessibility, .dashboard-feedback, .reader-exclude';
    const reader = {
        synth: ('speechSynthesis' in window && 'SpeechSynthesisUtterance' in window) ? window.speechSynthesis : null,
        segments: [],
        index: 0,
        source: null,
        selectionRange: null,
        lastPage: null,
        sourceLabel: '',
        utterance: null,
        playing: false,
        paused: false,
        voices: [],
        speed: 1,
        pitch: 1,
        volume: 1,
        observer: null,
        signature: '',
        enabled: true
    };
    window.SadacharReader = {
        setElement: (element, label) => setSource(element, label),
        rememberPage: element => { reader.lastPage = element || null; },
        setText: (text, label) => setText(text, label),
        readPage: () => readPage(),
        readSelection: () => readSelection(),
        play: () => play(),
        pause: () => pause(),
        resume: () => resume(),
        toggle: () => toggle(),
        stop: (message) => stop(true, message),
        setSpeed: (value) => { reader.speed = Number(value) || 1; },
        setEnabled: enabled => { reader.enabled = !!enabled; if (!reader.enabled) stop(true, 'Read aloud is disabled in Accessibility Settings.'); else updateControls(); },
        isAvailable: () => !!reader.synth
    };

    function status(message) {
        document.querySelectorAll('#tts-status, [data-reader-status]').forEach(el => { el.textContent = message || ''; });
    }

    function updateControls() {
        const play = document.getElementById('tts-play-btn');
        if (play) {
            play.setAttribute('aria-label', reader.paused || !reader.playing ? 'Play or resume reading aloud' : 'Pause reading aloud');
            play.innerHTML = reader.playing ? '<i class="bi bi-pause-fill" aria-hidden="true"></i> Pause' : '<i class="bi bi-play-fill" aria-hidden="true"></i> Play';
        }
        const stopButton = document.getElementById('tts-stop-btn');
        if (stopButton) stopButton.disabled = !reader.playing && !reader.paused;
        const pauseButton = document.getElementById('tts-pause-btn');
        if (pauseButton) pauseButton.disabled = !reader.playing;
        const resumeButton = document.getElementById('tts-resume-btn');
        if (resumeButton) resumeButton.disabled = !reader.paused;
        document.querySelectorAll('[data-reader-action="stop"]').forEach(button => { button.disabled = !reader.playing && !reader.paused; });
        const counter = document.getElementById('tts-sentence-counter');
        if (counter) counter.textContent = reader.segments.length ? `Part ${Math.min(reader.index + 1, reader.segments.length)} of ${reader.segments.length}` : 'No content loaded';
        const cannotRead = !reader.synth || !reader.enabled;
        document.querySelectorAll('#tts-play-btn, #tts-read-selection, #tts-read-page, [data-reader-action="read-page"], [data-reader-action="read-selection"], [data-reader-action="toggle"]').forEach(button => { button.disabled = cannotRead; });
    }

    function clearHighlight() {
        if (window.CSS && CSS.highlights) CSS.highlights.delete('sadachar-reader-current');
        document.querySelectorAll('.reader-sentence.active').forEach(el => el.classList.remove('active'));
        document.querySelectorAll('.reader-source-active').forEach(el => el.classList.remove('reader-source-active'));
    }

    function announceUnavailable() {
        status('Read aloud is unavailable because this browser does not support speech synthesis.');
        const capability = document.getElementById('tts-capability');
        if (capability) capability.textContent = 'Speech synthesis unavailable';
        document.querySelectorAll('#tts-play-btn, #tts-stop-btn, #tts-pause-btn, #tts-resume-btn, #tts-prev-btn, #tts-next-btn, #tts-read-selection, #tts-read-page, [data-reader-action]').forEach(button => {
            if ('disabled' in button) button.disabled = true;
        });
    }

    function isVisible(element) {
        if (!element) return false;
        for (let current = element; current && current !== document.documentElement; current = current.parentElement) {
            if (current.matches(excluded)) return false;
            const style = getComputedStyle(current);
            if (style.display === 'none' || style.visibility === 'hidden' || style.visibility === 'collapse') return false;
        }
        return true;
    }

    function getTextBlocks(root) {
        if (!root || !isVisible(root)) return [];
        const nodes = [...root.querySelectorAll('h1,h2,h3,h4,h5,h6,p,li,blockquote,td,th,dd,dt,summary,figcaption,pre,article,.lesson-copy')]
            .filter(node => isVisible(node) && !node.closest('button,nav,aside,[aria-hidden="true"]'));
        const topLevel = nodes.filter(node => !nodes.some(other => other !== node && other.contains(node)));
        return topLevel.length ? topLevel : [root];
    }

    function normalizedTextAndMap(block) {
        const walker = document.createTreeWalker(block, NodeFilter.SHOW_TEXT, {
            acceptNode(node) {
                if (!node.nodeValue.trim() || node.parentElement?.closest(excluded)) return NodeFilter.FILTER_REJECT;
                let parent = node.parentElement;
                while (parent && parent !== block) {
                    if (!isVisible(parent)) return NodeFilter.FILTER_REJECT;
                    parent = parent.parentElement;
                }
                return NodeFilter.FILTER_ACCEPT;
            }
        });
        let value = '';
        const map = [];
        let pendingSpace = null;
        while (walker.nextNode()) {
            const node = walker.currentNode;
            const raw = node.nodeValue;
            for (let i = 0; i < raw.length; i++) {
                if (/\s/.test(raw[i])) {
                    if (value && !pendingSpace) pendingSpace = { node, offset: i };
                    continue;
                }
                if (pendingSpace) {
                    value += ' ';
                    map.push(pendingSpace);
                    pendingSpace = null;
                }
                value += raw[i];
                map.push({ node, offset: i });
            }
        }
        return { value, map };
    }

    function buildSegments(root) {
        const segments = [];
        getTextBlocks(root).forEach(block => {
            const { value, map } = normalizedTextAndMap(block);
            const matcher = /[^.!?\u0964\u0965。！？\n]+[.!?\u0964\u0965。！？]+|[^.!?\u0964\u0965。！？\n]+$/gu;
            let match;
            while ((match = matcher.exec(value))) {
                const text = match[0].trim();
                if (!text) continue;
                const leading = match[0].indexOf(text);
                const start = match.index + leading;
                segments.push({ text, block, map, start, end: start + text.length });
            }
            if (!segments.some(segment => segment.block === block) && value.trim()) {
                segments.push({ text: value.trim(), block, map, start: value.indexOf(value.trim()), end: value.trim().length + value.indexOf(value.trim()) });
            }
        });
        return segments;
    }

    function cleanupObserver() {
        reader.observer?.disconnect();
        reader.observer = null;
    }

    function observeSource() {
        cleanupObserver();
        if (!reader.source || !('MutationObserver' in window)) return;
        reader.signature = reader.source.innerText || reader.source.textContent || '';
        reader.observer = new MutationObserver(() => {
            const latest = reader.source?.innerText || reader.source?.textContent || '';
            if (latest === reader.signature) return;
            reader.signature = latest;
            if (reader.playing || reader.paused) stop(true, 'Page content changed. Press Play to read the updated content.');
            else setSource(reader.source, reader.sourceLabel, false);
        });
        reader.observer.observe(reader.source, { childList: true, characterData: true, subtree: true });
    }

    function setSource(element, label, watch = true) {
        stop(true);
        reader.selectionRange = null;
        reader.source = element;
        reader.sourceLabel = label || 'current page';
        reader.segments = buildSegments(element);
        reader.index = 0;
        renderTranscript();
        const sourceLabel = document.getElementById('tts-source-label');
        if (sourceLabel) sourceLabel.textContent = `Source: ${reader.sourceLabel}`;
        status(reader.segments.length ? `${reader.segments.length} reading parts ready.` : 'No readable content found on this page.');
        updateControls();
        if (watch) observeSource();
    }

    function setText(text, label) {
        cleanupObserver();
        stop(true);
        reader.selectionRange = null;
        reader.source = null;
        reader.sourceLabel = label || 'selected text';
        const value = String(text || '').replace(/\s+/g, ' ').trim();
        reader.segments = [];
        const matcher = /[^.!?\u0964\u0965。！？]+[.!?\u0964\u0965。！？]+|[^.!?\u0964\u0965。！？]+$/gu;
        let match;
        while ((match = matcher.exec(value))) reader.segments.push({ text: match[0].trim(), block: null, map: [], start: 0, end: 0 });
        if (!reader.segments.length && value) reader.segments.push({ text: value, block: null, map: [], start: 0, end: 0 });
        reader.index = 0;
        renderTranscript();
        const sourceLabel = document.getElementById('tts-source-label');
        if (sourceLabel) sourceLabel.textContent = `Source: ${reader.sourceLabel}`;
        status(reader.segments.length ? `${reader.segments.length} reading parts ready.` : 'No readable content found.');
        updateControls();
    }

    function renderTranscript() {
        const host = document.getElementById('karaoke-reader-text');
        if (!host) return;
        host.replaceChildren();
        if (!reader.segments.length) {
            host.textContent = 'No readable content is available. Open a lesson or page with learning content, then choose Read aloud.';
            return;
        }
        reader.segments.forEach((segment, index) => {
            const span = document.createElement('span');
            span.className = 'reader-sentence';
            span.dataset.idx = String(index);
            span.textContent = `${segment.text} `;
            host.appendChild(span);
        });
    }

    function activeAppScreen() {
        const active = document.querySelector('.screen-view.active');
        return active?.id === 'screen-tts-reader' ? reader.lastPage : active;
    }

    function readPage() {
        const activeApp = document.querySelector('.screen-view.active');
        if (activeApp?.id === 'screen-tts-reader') {
            if (reader.source && reader.lastPage && (reader.source === reader.lastPage || reader.lastPage.contains(reader.source)) && reader.segments.length) { play(); return; }
            if (reader.lastPage) {
                const heading = reader.lastPage.querySelector('h1,h2')?.textContent.trim() || 'current page';
                setSource(reader.lastPage, heading);
                play();
                return;
            }
        }
        const dashboard = document.getElementById('dashboard-main');
        const root = dashboard || activeAppScreen() || reader.lastPage || document.querySelector('main');
        if (!root) { setText('', 'current page'); return; }
        setSource(root, root.id === 'dashboard-main' ? (document.title || 'current page') : (root.querySelector('h1,h2')?.textContent.trim() || 'current page'));
        play();
    }

    function readSelection() {
        const selection = window.getSelection();
        const text = selection?.toString().trim();
        if (!text) { status('Select text in the lesson or study material first.'); return; }
        const range = selection.rangeCount ? selection.getRangeAt(0) : null;
        const selectedNode = range?.commonAncestorContainer;
        const selectedElement = selectedNode?.nodeType === Node.ELEMENT_NODE ? selectedNode : selectedNode?.parentElement;
        const transcript = document.getElementById('karaoke-reader-text');
        const inTranscript = !!(transcript && selectedElement && (selectedElement === transcript || transcript.contains(selectedElement)));
        const contentRoot = document.getElementById('dashboard-main') || activeAppScreen() || reader.lastPage;
        const inPageContent = !!(contentRoot && selectedElement && (selectedElement === contentRoot || contentRoot.contains(selectedElement)) && isVisible(selectedElement));
        if (!inPageContent && !inTranscript) { status('Select text in the visible lesson or page content, not the navigation or controls.'); return; }
        const selectedRange = range && !inTranscript ? range.cloneRange() : null;
        setText(text, 'selected text');
        reader.selectionRange = selectedRange;
        if (selectedRange && window.CSS?.highlights && window.Highlight) CSS.highlights.set('sadachar-reader-current', new Highlight(selectedRange));
        play();
    }

    function highlightCurrent(charIndex, charLength) {
        clearHighlight();
        const segment = reader.segments[reader.index];
        if (!segment) return;
        segment.block?.classList.add('reader-source-active');
        const transcriptSegment = document.querySelector(`#karaoke-reader-text .reader-sentence[data-idx="${reader.index}"]`);
        transcriptSegment?.classList.add('active');
        if (transcriptSegment && document.getElementById('screen-tts-reader')?.classList.contains('active')) transcriptSegment.scrollIntoView({ block: 'nearest' });
        if (reader.selectionRange && window.CSS?.highlights && window.Highlight) {
            CSS.highlights.set('sadachar-reader-current', new Highlight(reader.selectionRange.cloneRange()));
            return;
        }
        segment.block?.scrollIntoView({ block: 'nearest', behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth' });
        if (!segment.block || !segment.map.length || !window.CSS?.highlights || !window.Highlight) return;
        const offset = Math.min(segment.text.length - 1, Math.max(0, charIndex || 0));
        const length = Math.max(1, charLength || 1);
        const from = segment.map[segment.start + offset];
        const to = segment.map[Math.min(segment.end - 1, segment.start + offset + length - 1)];
        if (!from || !to || from.node !== to.node && !segment.block.contains(from.node)) return;
        const range = document.createRange();
        range.setStart(from.node, from.offset);
        range.setEnd(to.node, Math.min(to.node.length, to.offset + 1));
        CSS.highlights.set('sadachar-reader-current', new Highlight(range));
    }

    function selectedVoice(text) {
        const select = document.getElementById('tts-voice-select') || document.getElementById('dashboard-voice-select');
        const selected = reader.voices.find(voice => voice.voiceURI === select?.value || voice.name === select?.value);
        if (selected) return selected;
        const wanted = /[\u0900-\u097f]/.test(text) ? /^hi([-_]|$)/i : /^en([-_]|$)/i;
        return reader.voices.find(voice => wanted.test(voice.lang)) || null;
    }

    function speakCurrent() {
        if (!reader.synth) { announceUnavailable(); return; }
        if (!reader.segments.length) { status('No readable content is available.'); return; }
        if (reader.index >= reader.segments.length) reader.index = 0;
        reader.synth.cancel();
        const segment = reader.segments[reader.index];
        const utterance = new SpeechSynthesisUtterance(segment.text);
        utterance.rate = reader.speed;
        utterance.pitch = reader.pitch;
        utterance.volume = reader.volume;
        utterance.voice = selectedVoice(segment.text);
        utterance.lang = utterance.voice?.lang || (/[\u0900-\u097f]/.test(segment.text) ? 'hi-IN' : 'en-US');
        reader.utterance = utterance;
        reader.playing = true;
        reader.paused = false;
        updateControls();
        utterance.onstart = () => { status(`Reading part ${reader.index + 1} of ${reader.segments.length}.`); };
        utterance.onboundary = event => {
            if (typeof event.charIndex === 'number' && event.name !== 'sentence') highlightCurrent(event.charIndex, event.charLength || 1);
        };
        utterance.onerror = event => {
            if (event.error === 'canceled' || event.error === 'interrupted') return;
            reader.playing = false;
            reader.paused = false;
            updateControls();
            status(`Speech could not be completed: ${event.error || 'the selected voice is unavailable'}.`);
        };
        utterance.onend = () => {
            if (reader.utterance !== utterance) return;
            if (reader.index < reader.segments.length - 1) {
                reader.index++;
                speakCurrent();
            } else {
                reader.playing = false;
                reader.paused = false;
                reader.utterance = null;
                updateControls();
                status('Reading complete.');
            }
        };
        reader.synth.speak(utterance);
    }

    function play() {
        if (!reader.enabled) { status('Read aloud is disabled in Accessibility Settings.'); return; }
        if (!reader.synth) { announceUnavailable(); return; }
        if (reader.paused) { resume(); return; }
        if (reader.playing) return;
        if (!reader.segments.length) readPage();
        else speakCurrent();
    }
    function pause() {
        if (!reader.synth || !reader.playing) return;
        reader.synth.pause();
        reader.playing = false;
        reader.paused = true;
        updateControls();
        status('Reading paused.');
    }
    function resume() {
        if (!reader.synth || !reader.paused) return;
        reader.synth.resume();
        reader.playing = true;
        reader.paused = false;
        updateControls();
        status('Reading resumed.');
    }
    function toggle() { if (reader.playing) pause(); else if (reader.paused) resume(); else play(); }
    function stop(reset = true, message = 'Reading stopped.') {
        if (reader.synth) reader.synth.cancel();
        reader.playing = false;
        reader.paused = false;
        reader.utterance = null;
        if (reset) reader.index = 0;
        clearHighlight();
        updateControls();
        if (message) status(message);
    }
    function move(delta) {
        if (!reader.segments.length) return;
        reader.index = Math.max(0, Math.min(reader.segments.length - 1, reader.index + delta));
        if (reader.playing || reader.paused) speakCurrent();
        else { clearHighlight(); document.querySelector(`#karaoke-reader-text .reader-sentence[data-idx="${reader.index}"]`)?.classList.add('active'); updateControls(); }
    }

    function loadVoices() {
        if (!reader.synth) return;
        reader.voices = reader.synth.getVoices().filter(voice => /^(en|hi)([-_]|$)/i.test(voice.lang));
        document.querySelectorAll('#tts-voice-select, #dashboard-voice-select').forEach(select => {
            const oldValue = select.value;
            select.replaceChildren();
            const auto = document.createElement('option');
            auto.value = '';
            auto.textContent = 'Automatic (match English or Hindi text)';
            select.appendChild(auto);
            reader.voices.forEach(voice => {
                const option = document.createElement('option');
                option.value = voice.voiceURI || voice.name;
                option.textContent = `${voice.name} (${voice.lang})${voice.default ? ' — default' : ''}`;
                select.appendChild(option);
            });
            if (reader.voices.some(voice => (voice.voiceURI || voice.name) === oldValue)) select.value = oldValue;
        });
        if (!reader.playing) {
            status(reader.voices.length
                ? 'English and Hindi browser voices are ready where installed.'
                : 'Speech synthesis is available, but this browser has not provided an English or Hindi voice yet.');
        }
    }

    function bindControls() {
        if (!reader.synth) { announceUnavailable(); return; }
        const capability = document.getElementById('tts-capability');
        if (capability) capability.textContent = 'Browser speech available';
        reader.synth.addEventListener?.('voiceschanged', loadVoices);
        reader.synth.onvoiceschanged = loadVoices;
        loadVoices();
        document.getElementById('tts-play-btn')?.addEventListener('click', toggle);
        document.getElementById('tts-pause-btn')?.addEventListener('click', pause);
        document.getElementById('tts-resume-btn')?.addEventListener('click', resume);
        document.getElementById('tts-stop-btn')?.addEventListener('click', () => stop());
        document.getElementById('tts-prev-btn')?.addEventListener('click', () => move(-1));
        document.getElementById('tts-next-btn')?.addEventListener('click', () => move(1));
        document.getElementById('tts-read-selection')?.addEventListener('click', readSelection);
        document.getElementById('tts-read-page')?.addEventListener('click', readPage);
        document.getElementById('tts-speed-slider')?.addEventListener('input', event => {
            reader.speed = Number(event.target.value) || 1;
            const label = document.getElementById('tts-speed-label');
            if (label) label.textContent = `${reader.speed.toFixed(2).replace(/0$/, '').replace(/\.0$/, '')}×`;
        });
        document.getElementById('tts-pitch-slider')?.addEventListener('input', event => { reader.pitch = Number(event.target.value) || 1; });
        document.getElementById('tts-volume-slider')?.addEventListener('input', event => {
            reader.volume = Number(event.target.value);
            const label = document.getElementById('tts-volume-label');
            if (label) label.textContent = `${Math.round(reader.volume * 100)}%`;
        });
        document.getElementById('dashboard-reader-speed')?.addEventListener('input', event => {
            reader.speed = Number(event.target.value) || 1;
            const speed = document.getElementById('tts-speed-slider');
            const label = document.getElementById('tts-speed-label');
            if (speed) speed.value = String(reader.speed);
            if (label) label.textContent = `${reader.speed}×`;
        });
        document.getElementById('tts-speed-slider')?.addEventListener('input', event => {
            const speed = document.getElementById('dashboard-reader-speed');
            if (speed) speed.value = event.target.value;
        });
        document.getElementById('tts-voice-select')?.addEventListener('change', () => { if (reader.playing) speakCurrent(); });
        document.querySelectorAll('[data-reader-action]').forEach(button => button.addEventListener('click', () => {
            const action = button.dataset.readerAction;
            if (action === 'read-page') readPage();
            else if (action === 'read-selection') readSelection();
            else if (action === 'toggle') toggle();
            else if (action === 'pause') pause();
            else if (action === 'resume') resume();
            else if (action === 'stop') stop();
        }));
        const dashboardVoice = document.getElementById('dashboard-voice-select');
        dashboardVoice?.addEventListener('change', () => { if (reader.playing) speakCurrent(); });
        if (!reader.voices.length) status('Speech synthesis is available, but this browser has not provided an English or Hindi voice yet.');
        else status('Ready to read. English and Hindi browser voices are available where installed.');
        updateControls();
    }

    document.addEventListener('DOMContentLoaded', () => {
        bindControls();
        window.addEventListener('pagehide', () => stop(true, 'Reading stopped because the page was closed.'));
        window.addEventListener('beforeunload', () => stop(true, 'Reading stopped because you navigated away.'));
        document.addEventListener('visibilitychange', () => { if (document.visibilityState === 'hidden') stop(true, 'Reading stopped because you left this page.'); });
        document.addEventListener('keydown', event => {
            const target = event.target;
            if (event.altKey && event.key.toLowerCase() === 'r' && !/input|textarea|select/i.test(target.tagName)) { event.preventDefault(); toggle(); }
        });
        document.addEventListener('click', event => {
            const link = event.target.closest('a[href]');
            if (link && link.target !== '_blank' && link.origin === location.origin && link.href !== location.href) stop(true, 'Reading stopped because you navigated to another page.');
        });
        window.addEventListener('hashchange', () => stop(true, 'Reading stopped because you navigated to another page.'));
        window.addEventListener('popstate', () => stop(true, 'Reading stopped because you navigated to another page.'));
    });
})();

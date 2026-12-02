document.addEventListener('DOMContentLoaded', () => {
    const body = document.body;
    const feedback = document.getElementById('dashboard-settings-feedback');
    const defaults = {
        fontSize: 100,
        fontFamily: 'default',
        theme: window.SadacharTheme?.getTheme() || 'light',
        lineSpacing: 1.6,
        reduceMotion: false,
        underlineLinks: false,
        readAloud: true
    };
    let preferences = { ...defaults };
    let requestToken = null;
    let saveTimer = null;

    function applyPreferences() {
        preferences.theme = window.SadacharTheme?.normalize(preferences.theme) || 'light';
        body.dataset.theme = preferences.theme;
        window.SadacharTheme?.setTheme(preferences.theme);
        body.style.setProperty('--dashboard-font-scale', `${preferences.fontSize}%`);
        body.style.setProperty('--dashboard-line-spacing', String(preferences.lineSpacing));
        body.style.fontFamily = preferences.fontFamily === 'mono'
            ? 'ui-monospace, SFMono-Regular, Consolas, monospace'
            : preferences.fontFamily === 'dyslexia'
                ? 'Verdana, Arial, sans-serif'
                : '';
        body.classList.toggle('dashboard-underline-links', preferences.underlineLinks);
        body.classList.toggle('dashboard-reduce-motion', preferences.reduceMotion);
    }

    async function savePreferences() {
        try {
            if (!requestToken) {
                const tokenResponse = await fetch('/api/account/csrf', { credentials: 'same-origin' });
                if (!tokenResponse.ok) throw new Error(`Security token request failed (${tokenResponse.status}).`);
                requestToken = (await tokenResponse.json()).requestToken;
            }

            const response = await fetch('/api/learning/preferences', {
                method: 'PUT',
                credentials: 'same-origin',
                headers: {
                    'Content-Type': 'application/json',
                    RequestVerificationToken: requestToken
                },
                body: JSON.stringify({ userId: '', ...preferences })
            });
            if (!response.ok) throw new Error(`Preference save failed (${response.status}).`);
            if (feedback) feedback.textContent = 'Accessibility settings saved.';
        } catch (error) {
            console.error('Dashboard accessibility settings could not be saved.', error);
            if (feedback) feedback.textContent = 'Settings could not be saved. Please try again.';
        }
    }

    function scheduleSave() {
        window.clearTimeout(saveTimer);
        saveTimer = window.setTimeout(savePreferences, 250);
    }

    fetch('/api/learning/preferences', { credentials: 'same-origin' })
        .then(response => {
            if (!response.ok) throw new Error(`Preference load failed (${response.status}).`);
            return response.json();
        })
        .then(value => {
            const savedTheme = window.SadacharTheme?.normalize(value.theme) || 'light';
            const localTheme = window.SadacharTheme?.getStoredTheme();
            preferences = { ...defaults, ...value, theme: localTheme || savedTheme };
            applyPreferences();
            if (localTheme && localTheme !== savedTheme) scheduleSave();
        })
        .catch(error => {
            console.error('Dashboard accessibility settings could not be loaded.', error);
            if (feedback) feedback.textContent = 'Saved accessibility settings are temporarily unavailable.';
            applyPreferences();
        });

    document.getElementById('dashboard-font-decrease')?.addEventListener('click', () => {
        preferences.fontSize = Math.max(80, preferences.fontSize - 10);
        applyPreferences();
        scheduleSave();
    });
    document.getElementById('dashboard-font-increase')?.addEventListener('click', () => {
        preferences.fontSize = Math.min(150, preferences.fontSize + 10);
        applyPreferences();
        scheduleSave();
    });
    window.addEventListener('sadachar:themechange', event => {
        preferences.theme = event.detail.theme;
        applyPreferences();
        scheduleSave();
    });

    document.getElementById('dashboard-read-aloud')?.addEventListener('click', () => {
        if (!('speechSynthesis' in window) || !('SpeechSynthesisUtterance' in window)) {
            if (feedback) feedback.textContent = 'Read aloud is not supported by this browser.';
            return;
        }
        window.speechSynthesis.cancel();
        const text = document.getElementById('dashboard-main')?.innerText.trim();
        if (!text) {
            if (feedback) feedback.textContent = 'There is no dashboard content to read.';
            return;
        }
        const utterance = new SpeechSynthesisUtterance(text);
        utterance.lang = document.documentElement.lang || 'en';
        utterance.onend = () => {
            const stop = document.getElementById('dashboard-stop-reading');
            if (stop) stop.disabled = true;
        };
        window.speechSynthesis.speak(utterance);
        const stop = document.getElementById('dashboard-stop-reading');
        if (stop) stop.disabled = false;
        if (feedback) feedback.textContent = 'Reading dashboard content aloud.';
    });

    document.getElementById('dashboard-stop-reading')?.addEventListener('click', () => {
        window.speechSynthesis?.cancel();
        const stop = document.getElementById('dashboard-stop-reading');
        if (stop) stop.disabled = true;
        if (feedback) feedback.textContent = 'Read aloud stopped.';
    });

    const shell = document.querySelector('.dashboard-shell');
    const sidebar = document.getElementById('dashboard-sidebar');
    const sidebarToggle = document.getElementById('dashboard-sidebar-toggle');
    const sidebarBackdrop = document.getElementById('dashboard-sidebar-backdrop');
    const mainColumn = document.querySelector('.dashboard-main-column');
    const mobileNavigation = window.matchMedia('(max-width: 760px)');

    function setNavigationOpen(open) {
        if (!shell || !sidebar || !sidebarToggle || !sidebarBackdrop) return;

        const isMobile = mobileNavigation.matches;
        if (isMobile) {
            body.classList.toggle('dashboard-nav-open', open);
            sidebarBackdrop.hidden = !open;
            sidebar.inert = !open;
            sidebar.setAttribute('aria-hidden', String(!open));
            if (mainColumn) {
                mainColumn.inert = open;
                mainColumn.setAttribute('aria-hidden', String(open));
            }
        } else {
            shell.classList.toggle('is-collapsed', !open);
            body.classList.remove('dashboard-nav-open');
            sidebarBackdrop.hidden = true;
            sidebar.inert = false;
            sidebar.setAttribute('aria-hidden', 'false');
            if (mainColumn) {
                mainColumn.inert = false;
                mainColumn.setAttribute('aria-hidden', 'false');
            }
        }

        sidebarToggle.setAttribute('aria-expanded', String(open));
        const label = isMobile
            ? (open ? 'Close navigation' : 'Open navigation')
            : (open ? 'Collapse navigation' : 'Expand navigation');
        sidebarToggle.setAttribute('aria-label', label);
        sidebarToggle.title = label;
    }

    if (shell && sidebar && sidebarToggle && sidebarBackdrop) {
        setNavigationOpen(!mobileNavigation.matches);

        sidebarToggle.addEventListener('click', () => {
            const isOpen = mobileNavigation.matches
                ? body.classList.contains('dashboard-nav-open')
                : !shell.classList.contains('is-collapsed');
            setNavigationOpen(!isOpen);
            if (!isOpen && mobileNavigation.matches) {
                sidebar.querySelector('.dashboard-nav-link')?.focus();
            }
        });

        sidebarBackdrop.addEventListener('click', () => {
            setNavigationOpen(false);
            sidebarToggle.focus();
        });

        sidebar.querySelectorAll('.dashboard-nav-link').forEach(link => {
            link.addEventListener('click', () => {
                if (mobileNavigation.matches) setNavigationOpen(false);
            });
        });

        document.addEventListener('keydown', event => {
            if (event.key === 'Escape' && body.classList.contains('dashboard-nav-open')) {
                setNavigationOpen(false);
                sidebarToggle.focus();
            } else if (event.key === 'Tab' && body.classList.contains('dashboard-nav-open')) {
                const focusable = [...sidebar.querySelectorAll('a[href], button:not(:disabled)')]
                    .filter(element => element.getClientRects().length > 0);
                const first = focusable[0];
                const last = focusable[focusable.length - 1];
                if (event.shiftKey && document.activeElement === first) {
                    event.preventDefault();
                    last?.focus();
                } else if (!event.shiftKey && document.activeElement === last) {
                    event.preventDefault();
                    first?.focus();
                }
            }
        });

        mobileNavigation.addEventListener('change', event => {
            if (event.matches) {
                setNavigationOpen(false);
            } else {
                setNavigationOpen(!shell.classList.contains('is-collapsed'));
            }
        });
    }

    function updateActiveNavigation() {
        if (!sidebar) return;

        const currentUrl = new URL(window.location.href);
        const lessonPage = /^\/Dashboard\/Lesson\/[^/]+$/i.test(currentUrl.pathname);
        const certificatePage = /^\/Dashboard\/Certificate\/[^/]+$/i.test(currentUrl.pathname);
        const links = [...sidebar.querySelectorAll('.dashboard-nav-link[href]')];
        let activeLink = null;

        if (lessonPage || certificatePage) {
            const activeRoute = lessonPage ? 'lesson' : 'certificate';
            activeLink = links.find(link => link.dataset.activeRoute === activeRoute);
        } else {
            activeLink = links.find(link => {
                const linkUrl = new URL(link.href, window.location.href);
                return linkUrl.pathname.replace(/\/$/, '') === currentUrl.pathname.replace(/\/$/, '')
                    && linkUrl.hash === currentUrl.hash;
            });
        }

        links.forEach(link => {
            if (link === activeLink) {
                link.setAttribute('aria-current', 'page');
            } else {
                link.removeAttribute('aria-current');
            }
        });
    }

    updateActiveNavigation();
    window.addEventListener('hashchange', updateActiveNavigation);
});

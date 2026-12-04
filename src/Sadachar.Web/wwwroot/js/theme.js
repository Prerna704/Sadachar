(function () {
    const storageKey = 'sadachar-theme';
    const legacyStorageKey = 'accessed_settings';
    const validThemes = new Set(['light', 'dark', 'high-contrast']);
    const root = document.documentElement;

    function normalizeTheme(value) {
        if (value === 'paper') return 'light';
        return validThemes.has(value) ? value : null;
    }

    function readLocalTheme() {
        try {
            const storedTheme = normalizeTheme(localStorage.getItem(storageKey));
            if (storedTheme) return storedTheme;

            const legacySettings = localStorage.getItem(legacyStorageKey);
            if (legacySettings) {
                const legacyTheme = JSON.parse(legacySettings).theme;
                if (legacyTheme !== 'paper') return normalizeTheme(legacyTheme);
            }
        } catch (error) {
            console.error('The saved display theme could not be read.', error);
        }

        return null;
    }

    function readCookieTheme() {
        const cookie = document.cookie.split(';').map(value => value.trim())
            .find(value => value.startsWith('Sadachar.Theme='));
        if (!cookie) return null;

        try {
            return normalizeTheme(decodeURIComponent(cookie.substring('Sadachar.Theme='.length)));
        } catch (error) {
            console.error('The saved display theme cookie could not be read.', error);
            return null;
        }
    }

    function getStoredTheme() {
        return readLocalTheme() || readCookieTheme();
    }

    function updateToggleButtons(theme) {
        const isDark = theme === 'dark';
        const actionLabel = `Switch to ${isDark ? 'light' : 'dark'} mode`;

        document.querySelectorAll('[data-theme-toggle]').forEach(button => {
            button.setAttribute('aria-label', actionLabel);
            button.setAttribute('aria-pressed', String(isDark));
            button.title = actionLabel;

            const label = button.querySelector('[data-theme-toggle-label]');
            if (label) label.textContent = isDark ? 'Light mode' : 'Dark mode';

            const moon = button.querySelector('[data-theme-icon="moon"]');
            const sun = button.querySelector('[data-theme-icon="sun"]');
            if (moon) moon.hidden = isDark;
            if (sun) sun.hidden = !isDark;
        });

        const themeColor = document.querySelector('meta[name="theme-color"]');
        if (themeColor) themeColor.content = isDark ? '#111021' : '#f7f5fc';
    }

    function applyBodyTheme(theme) {
        const body = document.body;
        if (!body) return false;

        body.dataset.theme = theme;
        body.classList.remove('theme-light', 'theme-dark', 'theme-high-contrast');
        body.classList.add(theme === 'high-contrast' ? 'theme-high-contrast' : `theme-${theme}`);
        updateToggleButtons(theme);
        return true;
    }

    function applyTheme(theme, options) {
        const normalizedTheme = normalizeTheme(theme);
        if (!normalizedTheme) throw new TypeError(`Unsupported Sadachar theme: ${theme}`);

        const settings = { persist: true, dispatch: false, ...options };
        root.dataset.theme = normalizedTheme;
        root.style.colorScheme = normalizedTheme === 'dark' ? 'dark' : 'light';
        applyBodyTheme(normalizedTheme);

        if (settings.persist) {
            try {
                localStorage.setItem(storageKey, normalizedTheme);
            } catch (error) {
                console.error('The display theme could not be saved to local storage.', error);
            }

            try {
                const secure = location.protocol === 'https:' ? '; Secure' : '';
                document.cookie = `Sadachar.Theme=${encodeURIComponent(normalizedTheme)}; Max-Age=31536000; Path=/; SameSite=Lax${secure}`;
            } catch (error) {
                console.error('The display theme could not be saved in a cookie.', error);
            }
        }

        if (settings.dispatch) {
            window.dispatchEvent(new CustomEvent('sadachar:themechange', {
                detail: { theme: normalizedTheme }
            }));
        }

        return normalizedTheme;
    }

    const initialTheme = getStoredTheme() || normalizeTheme(root.dataset.theme) || 'light';
    applyTheme(initialTheme, { persist: false });

    if (!document.body) {
        const observer = new MutationObserver(() => {
            if (applyBodyTheme(root.dataset.theme || initialTheme)) observer.disconnect();
        });
        observer.observe(root, { childList: true });
    }
    document.addEventListener('DOMContentLoaded', () => applyBodyTheme(root.dataset.theme || initialTheme), { once: true });

    document.addEventListener('click', event => {
        if (!(event.target instanceof Element)) return;
        const button = event.target.closest('[data-theme-toggle]');
        if (!button) return;

        event.preventDefault();
        const nextTheme = root.dataset.theme === 'dark' ? 'light' : 'dark';
        applyTheme(nextTheme, { dispatch: true });
    });

    window.SadacharTheme = {
        getTheme: () => normalizeTheme(root.dataset.theme) || 'light',
        getStoredTheme,
        normalize: normalizeTheme,
        setTheme: (theme, options) => applyTheme(theme, options)
    };
})();

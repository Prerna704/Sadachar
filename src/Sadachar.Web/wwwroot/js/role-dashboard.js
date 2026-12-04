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
        readAloud: true,
        emailNotifications: true,
        learningReminders: true,
        grievanceUpdates: true
    };
    let preferences = { ...defaults };
    let requestToken = null;
    let saveTimer = null;

    function applyPreferences() {
        preferences.theme = window.SadacharTheme?.normalize(preferences.theme) || 'light';
        body.dataset.theme = preferences.theme;
        window.SadacharTheme?.setTheme(preferences.theme);
        document.documentElement.style.fontSize = `${preferences.fontSize}%`;
        body.style.setProperty('--dashboard-font-scale', '100%');
        body.style.setProperty('--dashboard-line-spacing', String(preferences.lineSpacing));
        body.style.fontFamily = preferences.fontFamily === 'mono'
            ? 'ui-monospace, SFMono-Regular, Consolas, monospace'
            : preferences.fontFamily === 'dyslexia'
                ? 'Verdana, Arial, sans-serif'
                : '';
        body.classList.toggle('dashboard-underline-links', preferences.underlineLinks);
        body.classList.toggle('dashboard-reduce-motion', preferences.reduceMotion);
        window.SadacharReader?.setEnabled(preferences.readAloud !== false);
        const sizeLabel = document.getElementById('dashboard-text-size-label');
        if (sizeLabel) sizeLabel.textContent = `${preferences.fontSize}% text size`;
    }

    async function ensureRequestToken() {
        if (requestToken) return requestToken;
        const tokenResponse = await fetch('/api/account/csrf', { credentials: 'same-origin' });
        if (!tokenResponse.ok) throw new Error(`Security token request failed (${tokenResponse.status}).`);
        requestToken = (await tokenResponse.json()).requestToken;
        return requestToken;
    }

    async function savePreferences() {
        try {
            await ensureRequestToken();

            if (feedback) feedback.textContent = 'Saving your accessibility settings…';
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
            if (feedback) feedback.textContent = 'Accessibility settings saved to your account.';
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
            preferences = { ...defaults, ...value, theme: savedTheme };
            applyPreferences();
        })
        .catch(error => {
            console.error('Dashboard accessibility settings could not be loaded.', error);
            if (feedback) feedback.textContent = 'Saved accessibility settings are temporarily unavailable.';
            applyPreferences();
        });

    document.getElementById('dashboard-font-decrease')?.addEventListener('click', () => {
        const sizes = [90, 100, 125, 200];
        const index = sizes.findIndex(size => size >= preferences.fontSize);
        preferences.fontSize = sizes[Math.max(0, (index < 0 ? sizes.length - 1 : index) - 1)];
        applyPreferences();
        scheduleSave();
    });
    document.getElementById('dashboard-font-increase')?.addEventListener('click', () => {
        const sizes = [90, 100, 125, 200];
        const index = sizes.findIndex(size => size >= preferences.fontSize);
        preferences.fontSize = sizes[Math.min(sizes.length - 1, (index < 0 ? sizes.length - 1 : index) + 1)];
        applyPreferences();
        scheduleSave();
    });
    document.getElementById('dashboard-font-reset')?.addEventListener('click', () => {
        preferences.fontSize = 100;
        applyPreferences();
        scheduleSave();
    });
    window.addEventListener('sadachar:themechange', event => {
        preferences.theme = event.detail.theme;
        applyPreferences();
        scheduleSave();
    });

    document.querySelectorAll('[data-profile-cancel]').forEach(button => {
        button.addEventListener('click', () => window.location.replace('/Account/Profile'));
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
        const profilePage = /^\/Account\/(?:Profile|UpdateProfile|ChangePassword|SavePreferences)$/i.test(currentUrl.pathname);
        const links = [...sidebar.querySelectorAll('.dashboard-nav-link[href]')];
        let activeLink = null;

        if (lessonPage || certificatePage || profilePage) {
            const activeRoute = profilePage ? 'profile' : lessonPage ? 'lesson' : 'certificate';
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

    const lessonSection = document.querySelector('[data-lesson-tracker]');
    const trackedLessonId = lessonSection?.getAttribute('data-lesson-tracker');
    if (trackedLessonId) {
        const videoElement = lessonSection.querySelector('video');
        let activeStartedAt = document.hidden ? null : Date.now();
        let heartbeatTimer = null;

        async function postLessonSeconds(seconds, useKeepalive = false) {
            if (!seconds || seconds < 1) return;
            try {
                const token = await ensureRequestToken();
                await fetch('/api/learning/activities', {
                    method: 'POST',
                    credentials: 'same-origin',
                    keepalive: useKeepalive,
                    headers: {
                        'Content-Type': 'application/json',
                        RequestVerificationToken: token
                    },
                    body: JSON.stringify({
                        lessonId: trackedLessonId,
                        type: videoElement ? 'video' : 'lesson',
                        progressSeconds: Math.min(86400, seconds),
                        mediaPositionSeconds: videoElement ? Math.floor(videoElement.currentTime || 0) : null,
                        isCompleted: false
                    })
                });
            } catch (error) {
                console.error('Lesson learning activity could not be recorded.', error);
            }
        }

        function flushLessonTime(useKeepalive = false) {
            if (!activeStartedAt) return;
            const elapsedSeconds = Math.round((Date.now() - activeStartedAt) / 1000);
            activeStartedAt = document.hidden ? null : Date.now();
            if (elapsedSeconds >= 1) {
                postLessonSeconds(elapsedSeconds, useKeepalive);
            }
        }

        ensureRequestToken().catch(() => {});
        heartbeatTimer = window.setInterval(() => {
            if (!document.hidden && (!videoElement || !videoElement.paused)) {
                flushLessonTime(false);
            }
        }, 15000);

        if (videoElement) {
            videoElement.addEventListener('play', () => {
                if (!activeStartedAt) activeStartedAt = Date.now();
            });
            videoElement.addEventListener('pause', () => flushLessonTime(false));
            videoElement.addEventListener('ended', () => flushLessonTime(false));
        }

        document.addEventListener('visibilitychange', () => {
            if (document.hidden) {
                flushLessonTime(true);
            } else {
                activeStartedAt = Date.now();
            }
        });

        window.addEventListener('pagehide', () => {
            if (heartbeatTimer) window.clearInterval(heartbeatTimer);
            flushLessonTime(true);
        });

        lessonSection.querySelector('form')?.addEventListener('submit', () => {
            flushLessonTime(true);
        });
    }

    const mvcTabs = [...document.querySelectorAll('[data-mvc-profile-tab]')];
    const mvcPanels = [...document.querySelectorAll('[data-mvc-profile-panel]')];
    if (mvcTabs.length > 0 && mvcPanels.length > 0) {
        const selectMvcTab = tabName => {
            mvcTabs.forEach(tab => tab.setAttribute('aria-selected', String(tab.dataset.mvcProfileTab === tabName)));
            mvcPanels.forEach(panel => { panel.hidden = panel.dataset.mvcProfilePanel !== tabName; });
        };

        mvcTabs.forEach(tab => tab.addEventListener('click', () => selectMvcTab(tab.dataset.mvcProfileTab)));

        if (window.location.hash === '#security' || document.querySelector('[data-mvc-profile-panel="security"] .field-validation-error')) {
            selectMvcTab('security');
        }

        document.querySelectorAll('[data-copy-text]').forEach(btn => btn.addEventListener('click', async () => {
            const val = btn.dataset.copyText;
            if (!val) return;
            try {
                await navigator.clipboard.writeText(val);
                const original = btn.textContent;
                btn.textContent = 'Copied!';
                window.setTimeout(() => { btn.textContent = original; }, 1600);
            } catch {}
        }));

        const mvcPhotoInput = document.getElementById('profile-photo');
        const showMvcPhotoPreview = file => {
            if (!file) return;
            const label = document.getElementById('mvc-photo-selected-name');
            if (label) label.textContent = `Selected: ${file.name} (${Math.max(1, Math.round(file.size / 1024))} KB) — click Upload & save photo.`;
            const reader = new FileReader();
            reader.onload = () => {
                if (typeof reader.result !== 'string') return;
                ['mvc-profile-avatar-preview', 'mvc-photo-card-preview'].forEach(id => {
                    const img = document.getElementById(id);
                    if (img) { img.src = reader.result; img.hidden = false; }
                });
                ['mvc-profile-avatar-fallback', 'mvc-photo-card-fallback'].forEach(id => {
                    const fb = document.getElementById(id);
                    if (fb) fb.hidden = true;
                });
            };
            reader.readAsDataURL(file);
        };

        document.querySelectorAll('[data-mvc-photo-trigger]').forEach(btn => btn.addEventListener('click', () => {
            selectMvcTab('photo');
            mvcPhotoInput?.click();
        }));
        mvcPhotoInput?.addEventListener('change', () => showMvcPhotoPreview(mvcPhotoInput.files?.[0]));

        const mvcDropzone = document.getElementById('mvc-photo-dropzone');
        mvcDropzone?.addEventListener('dragover', event => { event.preventDefault(); mvcDropzone.classList.add('is-dragover'); });
        mvcDropzone?.addEventListener('dragleave', () => mvcDropzone.classList.remove('is-dragover'));
        mvcDropzone?.addEventListener('drop', event => {
            event.preventDefault();
            mvcDropzone.classList.remove('is-dragover');
            const file = event.dataTransfer?.files?.[0];
            if (file && mvcPhotoInput) {
                const transfer = new DataTransfer();
                transfer.items.add(file);
                mvcPhotoInput.files = transfer.files;
                showMvcPhotoPreview(file);
            }
        });

        document.querySelectorAll('[data-mvc-toggle-pw]').forEach(btn => btn.addEventListener('click', () => {
            const input = document.getElementById(btn.dataset.mvcTogglePw);
            if (!input) return;
            const show = input.type === 'password';
            input.type = show ? 'text' : 'password';
            btn.textContent = show ? 'Hide' : 'Show';
        }));

        document.querySelector('[data-mvc-pw-strength]')?.addEventListener('input', event => {
            const val = event.currentTarget.value || '';
            const bar = document.getElementById('mvc-pw-strength-bar');
            const label = document.getElementById('mvc-pw-strength-label');
            let score = 0;
            if (val.length >= 8) score++;
            if (/\d/.test(val)) score++;
            if (/[A-Z]/.test(val) && /[a-z]/.test(val)) score++;
            if (/[^A-Za-z0-9]/.test(val)) score++;
            const widths = ['0%', '28%', '55%', '80%', '100%'];
            const colors = ['transparent', '#dc3545', '#fd7e14', '#0d6efd', '#198754'];
            const texts = ['Use at least 8 characters and include a number.', 'Weak — include numbers and letters', 'Fair — keep going', 'Strong password', 'Very strong password'];
            if (bar) { bar.style.width = widths[score]; bar.style.backgroundColor = colors[score]; }
            if (label) label.textContent = texts[score];
        });
    }

    const teacherTabs = [...document.querySelectorAll('[data-teacher-tab]')];
    const teacherPanels = [...document.querySelectorAll('[data-teacher-panel]')];
    if (teacherTabs.length > 0 && teacherPanels.length > 0) {
        const selectTeacherTab = tabName => {
            teacherTabs.forEach(tab => tab.setAttribute('aria-selected', String(tab.dataset.teacherTab === tabName)));
            teacherPanels.forEach(panel => { panel.hidden = panel.dataset.teacherPanel !== tabName; });
        };

        teacherTabs.forEach(tab => tab.addEventListener('click', () => {
            selectTeacherTab(tab.dataset.teacherTab);
            window.history.replaceState(null, '', `#${tab.dataset.teacherTab}`);
        }));

        document.querySelectorAll('[data-teacher-jump]').forEach(btn => btn.addEventListener('click', event => {
            event.preventDefault();
            const target = btn.dataset.teacherJump;
            selectTeacherTab(target);
            window.history.replaceState(null, '', `#${target}`);
        }));

        const hashToTab = {
            '': 'overview',
            attendance: 'attendance',
            roster: 'roster',
            students: 'overview',
            progress: 'overview',
            activities: 'overview',
            curriculum: 'curriculum',
            reports: 'assessments',
            assessments: 'assessments',
            notifications: 'assessments'
        };

        const activateHashDestination = hashValue => {
            const cleanHash = (hashValue || '').replace(/^#/, '');
            const targetTab = hashToTab[cleanHash];
            if (targetTab) selectTeacherTab(targetTab);
            if (cleanHash) {
                requestAnimationFrame(() => {
                    document.getElementById(cleanHash)?.scrollIntoView({ behavior: 'smooth', block: 'start' });
                });
            } else {
                window.scrollTo({ top: 0, behavior: 'smooth' });
            }
            updateActiveNavigation();
        };

        activateHashDestination(window.location.hash);
        window.addEventListener('hashchange', () => activateHashDestination(window.location.hash));

        sidebar?.querySelectorAll('.dashboard-nav-link[href]').forEach(link => {
            link.addEventListener('click', () => {
                const linkUrl = new URL(link.href, window.location.href);
                if (linkUrl.pathname.replace(/\/$/, '') === window.location.pathname.replace(/\/$/, '')) {
                    if (mobileNavigation.matches) setNavigationOpen(false);
                    activateHashDestination(linkUrl.hash);
                }
            });
        });

        const attClassFilter = document.getElementById('attendance-class-filter');
        const attSectionFilter = document.getElementById('att-section-filter');
        const attDateInput = document.getElementById('att-date');
        const attDateDisplay = document.getElementById('att-date-display');
        const attLiveToast = document.getElementById('att-live-toast');

        const refreshAttendanceCounters = () => {
            let p = 0, a = 0, l = 0;
            document.querySelectorAll('[data-attendance-row]').forEach(card => {
                if (card.hidden) return;
                const val = card.querySelector('[data-att-hidden-status]')?.value;
                if (val === 'Present') p++;
                else if (val === 'Absent') a++;
                else if (val === 'Late') l++;
            });
            const elP = document.getElementById('att-count-present'); if (elP) elP.textContent = String(p);
            const elA = document.getElementById('att-count-absent'); if (elA) elA.textContent = String(a);
            const elL = document.getElementById('att-count-late'); if (elL) elL.textContent = String(l);
        };

        const filterAttendanceCards = () => {
            const cls = attClassFilter?.value || 'All Classes';
            const cat = attSectionFilter?.value || '';
            document.querySelectorAll('[data-attendance-row]').forEach(card => {
                const okClass = cls === 'All Classes' || card.dataset.classLevel === cls;
                const okCat = !cat || card.dataset.category === cat;
                card.hidden = !(okClass && okCat);
            });
            refreshAttendanceCounters();
        };
        attClassFilter?.addEventListener('change', filterAttendanceCards);
        attSectionFilter?.addEventListener('change', filterAttendanceCards);
        filterAttendanceCards();

        const syncDateLabel = () => {
            if (!attDateInput || !attDateDisplay || !attDateInput.value) return;
            const picked = new Date(`${attDateInput.value}T00:00:00`);
            const today = new Date(); today.setHours(0, 0, 0, 0);
            const formatted = picked.toLocaleDateString(undefined, { day: '2-digit', month: 'short', year: 'numeric' });
            attDateDisplay.textContent = picked.getTime() === today.getTime() ? `Today, ${formatted}` : formatted;
        };
        const shiftAttDate = delta => {
            if (!attDateInput || !attDateInput.value) return;
            const d = new Date(`${attDateInput.value}T00:00:00`);
            d.setDate(d.getDate() + delta);
            attDateInput.value = `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
            syncDateLabel();
        };
        attDateInput?.addEventListener('change', syncDateLabel);
        document.getElementById('att-prev-day')?.addEventListener('click', () => shiftAttDate(-1));
        document.getElementById('att-next-day')?.addEventListener('click', () => shiftAttDate(1));

        document.querySelectorAll('[data-att-view]').forEach(btn => btn.addEventListener('click', () => {
            const mode = btn.dataset.attView;
            document.querySelectorAll('[data-att-view]').forEach(b => {
                const active = b.dataset.attView === mode;
                b.classList.toggle('is-active', active);
                b.setAttribute('aria-pressed', String(active));
            });
            document.querySelectorAll('[data-att-grid]').forEach(grid => {
                grid.classList.toggle('is-list-view', mode === 'list');
            });
        }));

        const setCardStatusUi = (card, status) => {
            const hiddenInput = card.querySelector('[data-att-hidden-status]');
            if (hiddenInput) hiddenInput.value = status;
            card.querySelectorAll('[data-att-circle]').forEach(btn => {
                const selected = btn.dataset.attCircle === status;
                btn.classList.toggle('is-selected', selected);
                btn.setAttribute('aria-pressed', String(selected));
            });
            refreshAttendanceCounters();
        };

        document.querySelectorAll('[data-att-circle]').forEach(btn => btn.addEventListener('click', async () => {
            const card = btn.closest('[data-attendance-row]');
            if (!card) return;
            const status = btn.dataset.attCircle;
            const studentId = card.dataset.studentId;
            const studentName = card.querySelector('.att-card-meta strong')?.textContent || 'Student';
            setCardStatusUi(card, status);

            try {
                const token = await ensureRequestToken();
                const courseVal = document.getElementById('att-course')?.value;
                const resp = await fetch('/api/learning/teacher/attendance', {
                    method: 'POST',
                    credentials: 'same-origin',
                    headers: { 'Content-Type': 'application/json', RequestVerificationToken: token },
                    body: JSON.stringify({
                        studentUserId: studentId,
                        courseId: courseVal || null,
                        classLevel: card.dataset.classLevel || 'Class 10',
                        attendanceDate: attDateInput?.value ? `${attDateInput.value}T00:00:00` : new Date().toISOString(),
                        status
                    })
                });
                if (resp.ok && attLiveToast) {
                    attLiveToast.textContent = `Saved: ${studentName} marked ${status}.`;
                }
            } catch (error) {
                console.error('Attendance mark failed.', error);
            }
        }));

        document.getElementById('teacher-mark-all-present')?.addEventListener('click', () => {
            document.querySelectorAll('[data-attendance-row]').forEach(card => {
                if (!card.hidden) setCardStatusUi(card, 'Present');
            });
            if (attLiveToast) attLiveToast.textContent = 'All visible students set to Present. Click Take Attendance to save batch.';
        });

        const teacherChartCard = document.querySelector('[data-teacher-chart-card]');
        if (teacherChartCard) {
            const detail = document.getElementById('teacher-chart-detail');
            teacherChartCard.querySelectorAll('[data-teacher-chart-item]').forEach(item => {
                const show = () => {
                    if (detail && item.dataset.dayDetail) detail.textContent = item.dataset.dayDetail;
                };
                item.addEventListener('click', show);
                item.addEventListener('keydown', event => {
                    if (event.key === 'Enter' || event.key === ' ') {
                        event.preventDefault();
                        show();
                    }
                });
            });
        }

        const searchInput = document.getElementById('teacher-roster-search');
        const catFilter = document.getElementById('teacher-roster-cat-filter');
        const filterRoster = () => {
            const q = (searchInput?.value || '').trim().toLowerCase();
            const cat = catFilter?.value || '';
            document.querySelectorAll('[data-roster-row]').forEach(row => {
                const matchText = !q || (row.dataset.search || '').includes(q);
                const matchCat = !cat || row.dataset.category === cat;
                row.hidden = !(matchText && matchCat);
            });
        };
        searchInput?.addEventListener('input', filterRoster);
        catFilter?.addEventListener('change', filterRoster);
    }

    const weeklyChartCard = document.querySelector('[data-weekly-chart-card]');
    if (weeklyChartCard) {
        const modeButtons = [...weeklyChartCard.querySelectorAll('[data-chart-mode]')];
        const items = [...weeklyChartCard.querySelectorAll('[data-chart-item]')];
        const detailEl = document.getElementById('weekly-chart-detail');

        const setChartMode = mode => {
            modeButtons.forEach(btn => {
                const active = btn.dataset.chartMode === mode;
                btn.classList.toggle('is-active', active);
                btn.setAttribute('aria-pressed', String(active));
            });

            items.forEach(item => {
                const bar = item.querySelector('[data-chart-bar]');
                const valEl = item.querySelector('[data-chart-value]');
                if (!bar || !valEl) return;
                if (mode === 'minutes') {
                    bar.style.height = `${item.dataset.minHeight}%`;
                    valEl.innerHTML = `${item.dataset.minValue} <small>${item.dataset.minUnit}</small>`;
                } else {
                    bar.style.height = `${item.dataset.perfHeight}%`;
                    valEl.innerHTML = `${item.dataset.perfValue} <small>${item.dataset.perfUnit}</small>`;
                }
            });
        };

        modeButtons.forEach(btn => btn.addEventListener('click', () => setChartMode(btn.dataset.chartMode)));
        items.forEach(item => {
            const showDetail = () => {
                if (detailEl && item.dataset.dayDetail) detailEl.textContent = item.dataset.dayDetail;
            };
            item.addEventListener('click', showDetail);
            item.addEventListener('keydown', event => {
                if (event.key === 'Enter' || event.key === ' ') {
                    event.preventDefault();
                    showDetail();
                }
            });
        });
    }

    const progressHub = document.querySelector('[data-student-progress-hub]');
    const progressDataEl = document.getElementById('student-progress-data');
    if (progressHub && progressDataEl) {
        let pData = null;
        try {
            pData = JSON.parse(progressDataEl.textContent || '{}');
        } catch (err) {
            console.error('Could not parse student progress analytics payload.', err);
        }

        if (pData) {
            const tabButtons = [...progressHub.querySelectorAll('[data-progress-tab]')];
            const panels = [...progressHub.querySelectorAll('[data-progress-panel]')];
            const setProgressTab = target => {
                tabButtons.forEach(btn => {
                    const active = btn.dataset.progressTab === target;
                    btn.classList.toggle('is-active', active);
                    btn.setAttribute('aria-selected', String(active));
                });
                panels.forEach(panel => {
                    panel.hidden = target !== 'all' && panel.dataset.progressPanel !== target;
                });
            };
            tabButtons.forEach(btn => btn.addEventListener('click', () => setProgressTab(btn.dataset.progressTab)));

            // 1. Interactive SVG Donut Chart
            const donutSegGroup = progressHub.querySelector('[data-donut-segments]');
            const donutLegend = progressHub.querySelector('[data-donut-legend]');
            const donutCenterVal = progressHub.querySelector('[data-donut-center-value]');
            const donutCenterLbl = progressHub.querySelector('[data-donut-center-label]');
            const donutDetail = progressHub.querySelector('[data-donut-detail]');
            const donutModeBtns = [...progressHub.querySelectorAll('[data-donut-mode]')];

            const donutDatasets = {
                lessons: {
                    centerValue: `${pData.overallProgress || 0}%`,
                    centerLabel: 'Lessons Done',
                    slices: [
                        { label: 'Completed lessons', value: pData.completedLessons || 0, color: '#16a34a' },
                        { label: 'Remaining lessons', value: pData.remainingLessons || 0, color: '#7c67d6' }
                    ]
                },
                courses: {
                    centerValue: `${pData.enrolledCourses || 0}`,
                    centerLabel: 'Enrolled Courses',
                    slices: [
                        { label: 'Completed', value: pData.completedCourses || 0, color: '#16a34a' },
                        { label: 'In progress', value: pData.inProgressCourses || 0, color: '#6b55c8' },
                        { label: 'Not started', value: pData.notStartedCourses || 0, color: '#cbd5e1' }
                    ]
                },
                attendance: {
                    centerValue: `${pData.attendanceRate ?? 100}%`,
                    centerLabel: 'Attendance Rate',
                    slices: [
                        { label: 'Present / Late', value: pData.attendancePresent || 0, color: '#0ea5e9' },
                        { label: 'Absent / Other', value: Math.max(0, (pData.attendanceTotal || 0) - (pData.attendancePresent || 0)), color: '#f43f5e' }
                    ]
                }
            };

            const renderDonut = mode => {
                if (!donutSegGroup || !donutLegend) return;
                donutModeBtns.forEach(btn => {
                    const active = btn.dataset.donutMode === mode;
                    btn.classList.toggle('is-active', active);
                    btn.setAttribute('aria-pressed', String(active));
                });

                const ds = donutDatasets[mode] || donutDatasets.lessons;
                const total = ds.slices.reduce((sum, s) => sum + s.value, 0);
                const radius = 58;
                const circumference = 2 * Math.PI * radius;

                if (donutCenterVal) donutCenterVal.textContent = ds.centerValue;
                if (donutCenterLbl) donutCenterLbl.textContent = ds.centerLabel;
                donutSegGroup.innerHTML = '';
                donutLegend.innerHTML = '';

                if (total <= 0) {
                    if (donutDetail) donutDetail.textContent = 'No records yet for this metric. Start a lesson or attend a session to populate this chart.';
                    ds.slices.forEach(slice => {
                        const li = document.createElement('li');
                        li.innerHTML = `<div class="progress-legend-item"><span class="progress-legend-label"><span class="progress-legend-swatch" style="background:${slice.color}"></span>${slice.label}</span><strong>0</strong></div>`;
                        donutLegend.appendChild(li);
                    });
                    return;
                }

                let offset = 0;
                const segEls = [];
                const legBtns = [];
                const highlightSlice = index => {
                    segEls.forEach((el, idx) => {
                        el.classList.toggle('is-highlighted', idx === index);
                        el.classList.toggle('is-dimmed', index !== null && idx !== index);
                    });
                    legBtns.forEach((el, idx) => el.classList.toggle('is-active', idx === index));
                    if (index === null) {
                        if (donutCenterVal) donutCenterVal.textContent = ds.centerValue;
                        if (donutCenterLbl) donutCenterLbl.textContent = ds.centerLabel;
                        if (donutDetail) donutDetail.textContent = `Total ${ds.centerLabel.toLowerCase()}: ${total}. Hover or click any slice for exact counts.`;
                    } else {
                        const s = ds.slices[index];
                        const pct = Math.round((s.value * 100) / total);
                        if (donutCenterVal) donutCenterVal.textContent = `${pct}%`;
                        if (donutCenterLbl) donutCenterLbl.textContent = s.label;
                        if (donutDetail) donutDetail.textContent = `${s.label}: ${s.value} of ${total} (${pct}%).`;
                    }
                };

                ds.slices.forEach((slice, index) => {
                    const frac = slice.value / total;
                    const len = frac * circumference;
                    if (slice.value > 0) {
                        const circle = document.createElementNS('http://www.w3.org/2000/svg', 'circle');
                        circle.setAttribute('class', 'progress-donut-seg');
                        circle.setAttribute('cx', '80');
                        circle.setAttribute('cy', '80');
                        circle.setAttribute('r', String(radius));
                        circle.setAttribute('stroke', slice.color);
                        circle.setAttribute('stroke-dasharray', `${len} ${circumference}`);
                        circle.setAttribute('stroke-dashoffset', String(-offset));
                        circle.setAttribute('tabindex', '0');
                        circle.setAttribute('role', 'button');
                        circle.setAttribute('aria-label', `${slice.label}: ${slice.value} (${Math.round(frac * 100)}%)`);
                        circle.addEventListener('mouseenter', () => highlightSlice(index));
                        circle.addEventListener('focus', () => highlightSlice(index));
                        circle.addEventListener('click', () => highlightSlice(index));
                        donutSegGroup.appendChild(circle);
                        segEls.push(circle);
                    } else {
                        segEls.push(document.createElementNS('http://www.w3.org/2000/svg', 'g'));
                    }
                    offset += len;

                    const li = document.createElement('li');
                    const btn = document.createElement('button');
                    btn.type = 'button';
                    btn.className = 'progress-legend-item';
                    btn.innerHTML = `<span class="progress-legend-label"><span class="progress-legend-swatch" style="background:${slice.color}"></span>${slice.label}</span><strong>${slice.value} (${Math.round(frac * 100)}%)</strong>`;
                    btn.addEventListener('mouseenter', () => highlightSlice(index));
                    btn.addEventListener('focus', () => highlightSlice(index));
                    btn.addEventListener('click', () => highlightSlice(index));
                    li.appendChild(btn);
                    donutLegend.appendChild(li);
                    legBtns.push(btn);
                });

                highlightSlice(null);
            };
            donutModeBtns.forEach(btn => btn.addEventListener('click', () => renderDonut(btn.dataset.donutMode)));
            renderDonut('lessons');

            // 2. Interactive SVG Line & Area Trend Graph
            const trendGrid = progressHub.querySelector('[data-trend-grid]');
            const trendArea = progressHub.querySelector('[data-trend-area]');
            const trendLine = progressHub.querySelector('[data-trend-line]');
            const trendPoints = progressHub.querySelector('[data-trend-points]');
            const trendXLabels = progressHub.querySelector('[data-trend-xlabels]');
            const trendDetail = progressHub.querySelector('[data-trend-detail]');
            const trendModeBtns = [...progressHub.querySelectorAll('[data-trend-mode]')];

            const renderTrendGraph = mode => {
                if (!trendGrid || !trendArea || !trendLine || !trendPoints || !trendXLabels) return;
                trendModeBtns.forEach(btn => {
                    const active = btn.dataset.trendMode === mode;
                    btn.classList.toggle('is-active', active);
                    btn.setAttribute('aria-pressed', String(active));
                });

                const padL = 34, padR = 18, padT = 18, padB = 30;
                const width = 420, height = 185;
                const plotW = width - padL - padR;
                const plotH = height - padT - padB;
                const baseY = padT + plotH;

                let series = [];
                let unit = '%';
                if (mode === 'quizzes') {
                    const quizzes = Array.isArray(pData.quizzes) ? pData.quizzes : [];
                    series = quizzes.map(q => ({
                        xLabel: q.date,
                        val: q.score || 0,
                        detail: `${q.title} (${q.topic}): ${q.score}% on ${q.date}`
                    }));
                } else {
                    const weekly = Array.isArray(pData.weekly) ? pData.weekly : [];
                    unit = mode === 'minutes' ? ' min' : '%';
                    series = weekly.map(d => {
                        const val = mode === 'minutes' ? (d.minutes || 0) : (d.performance || 0);
                        const quizTxt = d.quizAvg != null ? ` · Quiz avg ${d.quizAvg}%` : '';
                        return {
                            xLabel: d.day,
                            val,
                            detail: `${d.fullDate}: ${d.performance}% performance · ${d.minutes} min studied · ${d.completedItems} item(s) completed${quizTxt}`
                        };
                    });
                }

                trendGrid.innerHTML = '';
                trendPoints.innerHTML = '';
                trendXLabels.innerHTML = '';

                if (series.length === 0) {
                    trendArea.setAttribute('points', '');
                    trendLine.setAttribute('points', '');
                    if (trendDetail) trendDetail.textContent = mode === 'quizzes'
                        ? 'No quiz scores recorded yet. Complete a quiz to plot your score trend.'
                        : 'No weekly activity recorded yet.';
                    return;
                }

                const rawMax = Math.max(...series.map(s => s.val));
                const maxVal = mode === 'minutes' ? Math.max(10, Math.ceil(rawMax / 10) * 10) : 100;

                [0, 0.25, 0.5, 0.75, 1].forEach(ratio => {
                    const y = baseY - ratio * plotH;
                    const line = document.createElementNS('http://www.w3.org/2000/svg', 'line');
                    line.setAttribute('class', 'progress-trend-gridline');
                    line.setAttribute('x1', String(padL));
                    line.setAttribute('x2', String(width - padR));
                    line.setAttribute('y1', String(y));
                    line.setAttribute('y2', String(y));
                    trendGrid.appendChild(line);

                    const label = document.createElementNS('http://www.w3.org/2000/svg', 'text');
                    label.setAttribute('class', 'progress-trend-axis-label');
                    label.setAttribute('x', '4');
                    label.setAttribute('y', String(y + 3));
                    label.textContent = `${Math.round(ratio * maxVal)}${mode === 'minutes' ? 'm' : '%'}`;
                    trendGrid.appendChild(label);
                });

                const coords = series.map((item, idx) => {
                    const x = series.length === 1
                        ? padL + plotW / 2
                        : padL + (idx * plotW) / (series.length - 1);
                    const y = baseY - (Math.min(maxVal, Math.max(0, item.val)) / maxVal) * plotH;
                    return { ...item, x, y };
                });

                const linePoints = coords.map(c => `${c.x.toFixed(1)},${c.y.toFixed(1)}`).join(' ');
                const areaPoints = `${coords[0].x.toFixed(1)},${baseY} ${linePoints} ${coords[coords.length - 1].x.toFixed(1)},${baseY}`;
                trendLine.setAttribute('points', linePoints);
                trendArea.setAttribute('points', areaPoints);

                const dotEls = [];
                const activatePoint = idx => {
                    dotEls.forEach((d, i) => d.classList.toggle('is-active', i === idx));
                    if (trendDetail && coords[idx]) trendDetail.textContent = coords[idx].detail;
                };

                coords.forEach((pt, idx) => {
                    const xTxt = document.createElementNS('http://www.w3.org/2000/svg', 'text');
                    xTxt.setAttribute('class', 'progress-trend-axis-label');
                    xTxt.setAttribute('x', String(pt.x));
                    xTxt.setAttribute('y', String(height - 8));
                    xTxt.setAttribute('text-anchor', 'middle');
                    xTxt.textContent = pt.xLabel;
                    trendXLabels.appendChild(xTxt);

                    const hit = document.createElementNS('http://www.w3.org/2000/svg', 'circle');
                    hit.setAttribute('class', 'progress-trend-hit');
                    hit.setAttribute('cx', String(pt.x));
                    hit.setAttribute('cy', String(pt.y));
                    hit.setAttribute('r', '14');
                    hit.addEventListener('mouseenter', () => activatePoint(idx));
                    hit.addEventListener('click', () => activatePoint(idx));
                    trendPoints.appendChild(hit);

                    const dot = document.createElementNS('http://www.w3.org/2000/svg', 'circle');
                    dot.setAttribute('class', 'progress-trend-dot');
                    dot.setAttribute('cx', String(pt.x));
                    dot.setAttribute('cy', String(pt.y));
                    dot.setAttribute('r', '4.5');
                    dot.setAttribute('tabindex', '0');
                    dot.setAttribute('role', 'button');
                    dot.setAttribute('aria-label', pt.detail);
                    dot.addEventListener('mouseenter', () => activatePoint(idx));
                    dot.addEventListener('focus', () => activatePoint(idx));
                    dot.addEventListener('click', () => activatePoint(idx));
                    trendPoints.appendChild(dot);
                    dotEls.push(dot);
                });

                const peakIdx = coords.reduce((best, cur, i, arr) => cur.val > arr[best].val ? i : best, 0);
                activatePoint(peakIdx);
            };

            trendModeBtns.forEach(btn => btn.addEventListener('click', () => renderTrendGraph(btn.dataset.trendMode)));
            renderTrendGraph('performance');

            // 3. Interactive Course Table (Search, Status Filter, Sort, Expandable Lessons, Bar-Click Filter)
            const tbody = progressHub.querySelector('[data-progress-tbody]');
            const searchInput = document.getElementById('progress-table-search');
            const statusSelect = document.getElementById('progress-table-status');
            const resetBtn = document.getElementById('progress-table-reset');
            const countLabel = progressHub.querySelector('[data-progress-table-count]');
            const emptyRow = progressHub.querySelector('[data-progress-empty-row]');
            const courseRows = [...progressHub.querySelectorAll('[data-course-row]')];
            const barButtons = [...progressHub.querySelectorAll('[data-course-bar-filter]')];

            const applyTableFilters = () => {
                const q = (searchInput?.value || '').trim().toLowerCase();
                const status = statusSelect?.value || 'all';
                let visible = 0;

                courseRows.forEach(row => {
                    const okQuery = !q || (row.dataset.search || '').includes(q);
                    const okStatus = status === 'all' || row.dataset.status === status;
                    const show = okQuery && okStatus;
                    row.hidden = !show;
                    if (show) visible++;

                    const drawer = progressHub.querySelector(`[data-lesson-drawer="${row.dataset.courseId}"]`);
                    const expandBtn = row.querySelector('[data-expand-lessons]');
                    if (drawer && !show) {
                        drawer.hidden = true;
                        expandBtn?.setAttribute('aria-expanded', 'false');
                    }
                });

                barButtons.forEach(btn => {
                    const match = q && btn.dataset.courseBarFilter?.toLowerCase() === q;
                    btn.classList.toggle('is-selected', Boolean(match));
                });

                if (countLabel) countLabel.textContent = `Showing ${visible} of ${courseRows.length} courses`;
                if (emptyRow) emptyRow.hidden = visible > 0 || courseRows.length === 0;
                if (resetBtn) resetBtn.hidden = !q && status === 'all';
            };

            searchInput?.addEventListener('input', applyTableFilters);
            statusSelect?.addEventListener('change', applyTableFilters);
            resetBtn?.addEventListener('click', () => {
                if (searchInput) searchInput.value = '';
                if (statusSelect) statusSelect.value = 'all';
                applyTableFilters();
            });

            barButtons.forEach(btn => btn.addEventListener('click', () => {
                const title = btn.dataset.courseBarFilter || '';
                if (searchInput) {
                    const isSame = searchInput.value.trim().toLowerCase() === title.toLowerCase();
                    searchInput.value = isSame ? '' : title;
                }
                if (statusSelect) statusSelect.value = 'all';
                applyTableFilters();
                progressHub.querySelector('[data-progress-panel="table"]')?.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
            }));

            progressHub.querySelectorAll('[data-expand-lessons]').forEach(btn => {
                btn.addEventListener('click', () => {
                    const id = btn.dataset.expandLessons;
                    const drawer = progressHub.querySelector(`[data-lesson-drawer="${id}"]`);
                    if (!drawer) return;
                    const open = drawer.hidden;
                    drawer.hidden = !open;
                    btn.setAttribute('aria-expanded', String(open));
                });
            });

            const sortButtons = [...progressHub.querySelectorAll('[data-sort-col]')];
            let sortState = { col: 'percent', dir: 'desc' };
            sortButtons.forEach(btn => btn.addEventListener('click', () => {
                if (!tbody) return;
                const col = btn.dataset.sortCol;
                const dir = sortState.col === col && sortState.dir === 'desc' ? 'asc' : 'desc';
                sortState = { col, dir };

                sortButtons.forEach(b => {
                    const active = b.dataset.sortCol === col;
                    b.setAttribute('aria-sort', active ? (dir === 'asc' ? 'ascending' : 'descending') : 'none');
                    const arrow = b.querySelector('span');
                    if (arrow) arrow.textContent = active ? (dir === 'asc' ? '↑' : '↓') : '↕';
                });

                const sorted = [...courseRows].sort((a, b) => {
                    const valA = a.dataset[col] ?? '';
                    const valB = b.dataset[col] ?? '';
                    const numCols = col === 'lessons' || col === 'minutes' || col === 'percent';
                    const cmp = numCols
                        ? Number(valA) - Number(valB)
                        : valA.localeCompare(valB);
                    return dir === 'asc' ? cmp : -cmp;
                });

                sorted.forEach(row => {
                    tbody.appendChild(row);
                    const drawer = progressHub.querySelector(`[data-lesson-drawer="${row.dataset.courseId}"]`);
                    if (drawer) tbody.appendChild(drawer);
                });
                if (emptyRow) tbody.appendChild(emptyRow);
            }));
        }
    }
});

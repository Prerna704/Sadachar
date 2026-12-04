/**
 * Sadachar / AccessEd UI/UX Core Engine
 * Implements accessible portal navigation, account-aware UI, speech synthesis, and API hooks
 */

// Global State
const AccessEdState = {
    currentRole: 'public',
    currentScreen: 'screen-landing',
    currentUser: null,
    accessibility: {
        fontSize: 100,
        fontFamily: 'default', // 'default' | 'dyslexia' | 'mono'
        lineSpacing: 1.6,
        theme: 'light', // 'light' | 'dark' | 'high-contrast'
        reduceMotion: false,
        visibleFocus: true,
        underlineLinks: false,
        readAloud: true,
        largeTargets: false,
        visualAlerts: false,
        simpleLanguage: false,
        voiceControl: false
    },
    speech: {
        synth: window.speechSynthesis || null,
        utterance: null,
        isPlaying: false,
        isPaused: false,
        currentSentenceIdx: 0,
        sentences: [],
        rate: 1.0,
        pitch: 1.0,
        volume: 1.0,
        selectedText: '',
        voice: null
    }
};

// Initialize Application
document.addEventListener('DOMContentLoaded', () => {
    loadAccessibilitySettings();
    initAppSidebar();
    initScreenNavigation();
    initAccessibilityControls();
    initHeaderSearch();
    initSpeechSynthesis();
    initKanbanBoard();
    initApiInteractions();
    initHomeNavigation();
    loadPublicLandingHighlights();
    const year = document.getElementById('home-year');
    if (year) year.textContent = new Date().getFullYear();
    loadCurrentAccount();
});

/* ==========================================================================
   Screen & Role Navigation
   ========================================================================== */

function navigateToScreen(screenId) {
    if (AccessEdState.currentScreen !== screenId) {
        if (screenId !== 'screen-tts-reader') stopSpeech();
        if (AccessEdState.currentScreen !== 'screen-tts-reader') {
            window.SadacharReader?.rememberPage(document.getElementById(AccessEdState.currentScreen));
        }
    }
    if (AccessEdState.currentScreen === 'screen-course-details' && screenId !== 'screen-course-details') {
        if (activeVideo && !activeVideo.paused) activeVideo.pause();
        stopLearningTimer();
    }
    const allScreens = document.querySelectorAll('.screen-view');
    allScreens.forEach(s => s.classList.remove('active'));

    const targetScreen = document.getElementById(screenId);
    if (targetScreen) {
        document.body.classList.toggle('public-landing', screenId === 'screen-landing');
        targetScreen.classList.add('active');
        AccessEdState.currentScreen = screenId;
        if (screenId === 'screen-course-details' && activeLesson && !activeLesson.isCompleted && !activeVideo) startLearningTimer();
        window.scrollTo({ top: 0, behavior: 'smooth' });

        // Update active class on nav items
        document.querySelectorAll('.sidebar-nav-item').forEach(item => {
            const isActive = item.getAttribute('data-screen') === screenId && item.style.display !== 'none';
            item.classList.toggle('active', isActive);
            const control = item.querySelector('a, button');
            if (isActive) control?.setAttribute('aria-current', 'page');
            else control?.removeAttribute('aria-current');
        });

        // Announce for screen readers
        const announcement = document.getElementById('screen-announcer');
        if (announcement) {
            const screenTitle = targetScreen.querySelector('h1, h2')?.innerText || screenId;
            announcement.innerText = `Navigated to ${screenTitle}`;
        }
        if (screenId === 'screen-support' && AccessEdState.currentUser) loadGrievanceTable({ silent: true });
    }
}

function initAppSidebar() {
    const wrapper = document.querySelector('.app-wrapper');
    const sidebar = document.getElementById('app-sidebar');
    const toggle = document.getElementById('app-sidebar-toggle');
    const backdrop = document.getElementById('app-sidebar-backdrop');
    const main = document.querySelector('.app-main');
    if (!wrapper || !sidebar || !toggle || !backdrop) return;

    const mobileNavigation = window.matchMedia('(max-width: 700px)');
    const compactSidebar = window.matchMedia('(max-width: 900px)');

    function setNavigationOpen(open) {
        if (mobileNavigation.matches) {
            wrapper.classList.toggle('is-sidebar-open', open);
            wrapper.classList.remove('is-sidebar-collapsed');
            document.body.classList.toggle('app-nav-open', open);
            backdrop.hidden = !open;
            sidebar.inert = !open;
            sidebar.setAttribute('aria-hidden', String(!open));
            if (main) {
                main.inert = open;
                main.setAttribute('aria-hidden', String(open));
            }
        } else {
            wrapper.classList.remove('is-sidebar-open');
            document.body.classList.remove('app-nav-open');
            wrapper.classList.toggle('is-sidebar-collapsed', !open);
            backdrop.hidden = true;
            sidebar.inert = false;
            sidebar.setAttribute('aria-hidden', 'false');
            if (main) {
                main.inert = false;
                main.setAttribute('aria-hidden', 'false');
            }
        }

        toggle.setAttribute('aria-expanded', String(open));
        const label = mobileNavigation.matches
            ? (open ? 'Close navigation' : 'Open navigation')
            : (open ? 'Collapse navigation' : 'Expand navigation');
        toggle.setAttribute('aria-label', label);
        toggle.title = label;
    }

    setNavigationOpen(!mobileNavigation.matches && !compactSidebar.matches);

    toggle.addEventListener('click', () => {
        const isOpen = mobileNavigation.matches
            ? wrapper.classList.contains('is-sidebar-open')
            : !wrapper.classList.contains('is-sidebar-collapsed');
        setNavigationOpen(!isOpen);
        if (!isOpen && mobileNavigation.matches) {
            sidebar.querySelector('.sidebar-nav-item a, .sidebar-nav-item button')?.focus();
        }
    });

    backdrop.addEventListener('click', () => {
        setNavigationOpen(false);
        toggle.focus();
    });

    sidebar.querySelectorAll('.sidebar-nav-item a, .sidebar-nav-item button').forEach(link => {
        link.addEventListener('click', () => {
            if (mobileNavigation.matches) setNavigationOpen(false);
        });
    });

    document.addEventListener('keydown', event => {
        if (event.key === 'Escape' && wrapper.classList.contains('is-sidebar-open')) {
            setNavigationOpen(false);
            toggle.focus();
        } else if (event.key === 'Tab' && wrapper.classList.contains('is-sidebar-open')) {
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

    window.addEventListener('resize', () => {
        if (mobileNavigation.matches) {
            setNavigationOpen(false);
        } else {
            setNavigationOpen(!compactSidebar.matches);
        }
    });
}

function initHomeNavigation() {
    const menuButton = document.querySelector('.home-menu-toggle');
    const nav = document.getElementById('home-nav');
    menuButton?.addEventListener('click', () => {
        const expanded = menuButton.getAttribute('aria-expanded') === 'true';
        menuButton.setAttribute('aria-expanded', String(!expanded));
        menuButton.setAttribute('aria-label', expanded ? 'Open navigation' : 'Close navigation');
        nav?.classList.toggle('is-open', !expanded);
    });
    nav?.querySelectorAll('a').forEach(link => link.addEventListener('click', event => {
        nav.classList.remove('is-open');
        menuButton?.setAttribute('aria-expanded', 'false');
        menuButton?.setAttribute('aria-label', 'Open navigation');
        const destination = link.dataset.navScreen;
        if (!destination) return;
        event.preventDefault();
        navigateHomeDestination(destination);
    }));
    document.getElementById('home-personalized')?.addEventListener('click', event => {
        const action = event.target.closest('[data-home-destination]');
        if (!action || !AccessEdState.currentUser) return;
        event.preventDefault();
        navigateHomeDestination(action.dataset.homeDestination);
    });
    document.querySelectorAll('[data-open-learning-catalog]').forEach(link => link.addEventListener('click', event => {
        event.preventDefault();
        navigateToScreen('screen-resources');
        Promise.all([lmsLoadCourses(), lmsLoadResources()]).catch(error => console.error('Catalog could not be loaded.', error));
        window.setTimeout(() => document.getElementById(link.getAttribute('href') === '#resource-search' ? 'resource-search' : 'available-courses-heading')?.scrollIntoView({ behavior: 'smooth', block: 'start' }), 80);
    }));
    document.querySelectorAll('[data-return-home]').forEach(link => link.addEventListener('click', event => {
        event.preventDefault();
        navigateToScreen('screen-landing');
    }));
    document.querySelectorAll('[data-home-access-proxy]').forEach(button => button.addEventListener('click', () => {
        document.getElementById(button.dataset.homeAccessProxy)?.click();
    }));
    document.querySelectorAll('[data-home-font-toggle]').forEach(button => button.addEventListener('click', () => {
        AccessEdState.accessibility.fontFamily = AccessEdState.accessibility.fontFamily === 'dyslexia' ? 'default' : 'dyslexia';
        applyAccessibilitySettings();
        button.setAttribute('aria-pressed', String(AccessEdState.accessibility.fontFamily === 'dyslexia'));
    }));

    document.querySelectorAll('#home-hero-cta').forEach(link => link.addEventListener('click', event => {
        if (!AccessEdState.currentUser) return;
        event.preventDefault();
        if (['student', 'parent', 'teacher'].includes(AccessEdState.currentRole)) {
            window.location.assign('/Dashboard');
            return;
        }
        const screen = ({ student: 'screen-student-dash', teacher: 'screen-teacher-dash', admin: 'screen-admin-dash', admin: 'screen-compliance' })[AccessEdState.currentRole];
        navigateToScreen(screen || 'screen-student-dash');
    }));
    document.getElementById('home-support-cta')?.addEventListener('click', event => {
        if (!AccessEdState.currentUser) return;
        event.preventDefault();
        navigateToScreen('screen-support');
    });
}

function initHeaderSearch() {
    const forms = document.querySelectorAll('#header-search-form, #home-header-search-form');
    forms.forEach(form => form.addEventListener('submit', event => {
        event.preventDefault();
        const input = form.querySelector('input[type="search"]');
        const query = input?.value.trim() || '';
        if (!query) { input?.focus(); return; }
        navigateToScreen('screen-resources');
        const courseSearch = document.getElementById('course-search');
        const resourceSearch = document.getElementById('resource-search');
        if (courseSearch) { courseSearch.value = query; courseSearch.dispatchEvent(new Event('input', { bubbles: true })); }
        if (resourceSearch) { resourceSearch.value = query; resourceSearch.dispatchEvent(new Event('input', { bubbles: true })); }
        Promise.all([lmsLoadCourses(), lmsLoadResources()]).catch(error => console.error('Header search could not load results.', error));
    }));
    const query = new URLSearchParams(window.location.search).get('q')?.trim();
    if (query) { const input = document.querySelector('#header-search-input, #home-header-search-input'); const form = input?.form; if (input && form) { input.value = query; window.setTimeout(() => form.requestSubmit(), 0); } }
}

function navigateHomeDestination(destination) {
    const roleScreens = { student: 'screen-student-dash', teacher: 'screen-teacher-dash', admin: 'screen-admin-dash', admin: 'screen-compliance' };
    let screen = 'screen-student-dash';
    let targetId = null;
    if (destination === 'dashboard') {
        if (['student', 'parent', 'teacher'].includes(AccessEdState.currentRole)) {
            window.location.assign('/Dashboard');
            return;
        }
        screen = roleScreens[AccessEdState.currentRole] || 'screen-student-dash';
    }
    else if (destination === 'home') { document.getElementById('home-personalized')?.scrollIntoView({ behavior: 'smooth', block: 'start' }); return; }
    else if (destination === 'learning') {
        screen = AccessEdState.currentRole === 'student' ? 'screen-student-dash' : 'screen-resources';
        if (AccessEdState.currentRole === 'student') targetId = 'continue-heading';
    } else if (destination === 'notifications') {
        if (['parent', 'teacher'].includes(AccessEdState.currentRole)) {
            window.location.assign('/Dashboard#notifications');
            return;
        }
        screen = roleScreens[AccessEdState.currentRole] || 'screen-student-dash';
        targetId = AccessEdState.currentRole === 'student' ? 'announcements-heading' : null;
    }
    else if (destination === 'courses') { screen = 'screen-resources'; targetId = 'available-courses-heading'; }
    else if (destination === 'activities') { window.location.assign('/Dashboard#activities'); return; }
    else if (destination === 'accessibility') { screen = 'screen-accessibility-settings'; targetId = 'screen6-heading'; }
    else if (destination === 'support') { screen = 'screen-support'; targetId = 'screen8-heading'; }
    else if (destination === 'compliance') { screen = 'screen-compliance'; targetId = 'screen11-heading'; }
    else if (destination === 'profile') { window.location.assign('/Account/Profile'); return; }
    navigateToScreen(screen);
    if (targetId) window.setTimeout(() => document.getElementById(targetId)?.scrollIntoView({ behavior: 'smooth', block: 'center' }), 80);
}

function setHomeQuickActions(role) {
    const host = document.getElementById('home-quick-actions');
    if (!host) return;
    const actionsByRole = {
        Student: [['Continue learning', 'learning'], ['Browse courses', 'courses'], ['Get support', 'support']],
        Parent: [['Children’s progress', 'dashboard'], ['Notifications', 'notifications'], ['Support center', 'support']],
        Teacher: [['Assigned students', 'dashboard'], ['Upcoming activities', 'activities'], ['Support center', 'support']],
        Teacher: [['Teacher workspace', 'dashboard'], ['Manage courses', 'courses'], ['Compliance center', 'compliance']],
        Admin: [['Admin overview', 'dashboard'], ['Manage courses', 'courses'], ['Compliance center', 'compliance']],
        Admin: [['Compliance reviews', 'compliance'], ['Governance support', 'support'], ['Learning resources', 'courses']]
    };
    const actions = actionsByRole[role] || [['My dashboard', 'dashboard'], ['Browse courses', 'courses'], ['View profile', 'profile']];
    host.innerHTML = actions.map(([label, destination], index) => `<a class="home-quick-action" href="#${destination}" data-home-destination="${destination}"><span class="home-quick-action-number">0${index + 1}</span><span>${lmsEscape(label)}</span><span class="home-quick-action-arrow" aria-hidden="true">→</span></a>`).join('');
}

async function renderHomePersonalization(data) {
    if (!AccessEdState.currentUser) return;
    const stats = data.stats;
    const statsHost = document.getElementById('home-personal-stats');
    const recommendationsHost = document.getElementById('home-personal-course-list');
    if (statsHost && stats) {
        const newAnnouncements = data.announcements.filter(item => !item.isRead).length;
        const values = [
            ['Enrolled courses', stats.enrolledCourses],
            ['Overall progress', `${stats.overallProgress}%`],
            ['Pending assignments', stats.pendingAssignments],
            ['New updates', newAnnouncements]
        ];
        statsHost.innerHTML = values.map(([label, value]) => `<article class="home-personal-stat"><strong>${lmsEscape(value)}</strong><span>${lmsEscape(label)}</span></article>`).join('');
    }
    if (!recommendationsHost) return;
    const recommendationTitle = document.getElementById('home-recommendations-title');
    const recommendationNote = document.getElementById('home-recommendations-note');
    if (recommendationTitle) recommendationTitle.textContent = 'Recommended lessons';
    if (recommendationNote) recommendationNote.textContent = 'Continue with the next incomplete lesson in your enrolled courses.';
    const lessons = data.recommendedLessons || [];
    recommendationsHost.innerHTML = lessons.length ? lessons.map(lesson => `<article class="home-personal-course"><div><span class="home-personal-course-subject">${lmsEscape(lesson.subject || 'Learning')}</span><h4>${lmsEscape(lesson.title)}</h4><p>Continue in ${lmsEscape(lesson.courseTitle)}.</p></div><button class="home-personal-course-link" type="button" data-resume-lesson="${lesson.id}">Start lesson <span aria-hidden="true">→</span></button></article>`).join('') : '<p class="home-personal-empty">Enroll in a course to get lesson recommendations here.</p>';
    recommendationsHost.querySelectorAll('[data-resume-lesson]').forEach(button => button.addEventListener('click', () => lmsOpenLesson(button.dataset.resumeLesson)));
    renderRoleSection('Enrolled courses and progress', (data.courses || []).length
        ? `<div class="home-role-list">${data.courses.map(course => `<article class="home-role-row home-role-progress-row"><div><strong>${lmsEscape(course.title)}</strong><small>${course.completed} of ${course.lessons.length} lessons complete</small><div class="home-progress-track" role="img" aria-label="${course.progress}% complete"><span style="width:${course.progress}%"></span></div></div><span class="home-role-score">${course.progress}%</span></article>`).join('')}</div>`
        : '<p class="home-personal-empty">You are not enrolled in a course yet. Browse the course catalog to get started.</p>');
    renderRoleSection('Pending activities', (data.pendingActivities || []).length
        ? `<div class="home-role-list">${data.pendingActivities.map(activity => `<article class="home-role-row"><div><strong>${lmsEscape(activity.title)}</strong><small>Assignment due ${new Date(activity.dueAtUtc).toLocaleString()}</small></div><a class="home-role-link" href="#learning" data-home-destination="learning">View course <span aria-hidden="true">→</span></a></article>`).join('')}</div>`
        : '<p class="home-personal-empty">No pending course activities right now.</p>');

}

function renderRoleSection(title, body) {
    const main = document.querySelector('#home-personalized .home-personal-main');
    if (!main) return;
    main.querySelector(`[data-role-section="${CSS.escape(title)}"]`)?.remove();
    const section = document.createElement('section');
    section.className = 'home-role-section';
    section.dataset.roleSection = title;
    const heading = document.createElement('h3');
    heading.textContent = title;
    section.append(heading);
    const content = document.createElement('div');
    content.innerHTML = body;
    section.append(content);
    main.append(section);
}

async function renderParentHome(data) {
    const title = document.getElementById('home-recommendations-title');
    const note = document.getElementById('home-recommendations-note');
    const list = document.getElementById('home-personal-course-list');
    const stats = document.getElementById('home-personal-stats');
    const statsTitle = document.getElementById('home-learning-summary-title');
    if (statsTitle) statsTitle.textContent = 'Family overview';
    if (title) title.textContent = 'Children’s learning progress';
    if (note) note.textContent = 'Course completion from your linked children’s learning activity.';
    const children = data.children || [];
    const progress = data.progress || [];
    if (list) list.innerHTML = progress.length ? progress.map(item => `<article class="home-personal-course"><div><span class="home-personal-course-subject">${lmsEscape(item.studentName)}</span><h4>${lmsEscape(item.courseTitle)}</h4><p>${item.completedLessons} of ${item.totalLessons} lessons complete.</p></div><div class="home-progress-track" role="img" aria-label="${item.progressPercent}% complete"><span style="width:${item.progressPercent}%"></span></div></article>`).join('') : '<p class="home-personal-empty">No enrolled courses are available for your linked children yet.</p>';
    const unread = (data.notifications || []).reduce((sum, item) => sum + item.unreadChildren, 0);
    if (stats) stats.innerHTML = [['Linked children', children.length], ['Enrolled courses', progress.length], ['Recent reports', (data.reports || []).length], ['Unread updates', unread]].map(([label, value]) => `<article class="home-personal-stat"><strong>${lmsEscape(value)}</strong><span>${lmsEscape(label)}</span></article>`).join('');
    renderRoleSection('Recent learning reports', (data.reports || []).length
        ? `<div class="home-role-list">${data.reports.map(report => `<article class="home-role-row"><div><strong>${lmsEscape(report.studentName)} · ${lmsEscape(report.title)}</strong><small>${lmsEscape(report.topic)} · ${new Date(report.attemptedAtUtc).toLocaleDateString()}</small></div><span class="home-role-score">${report.score}%</span></article>`).join('')}</div>`
        : '<p class="home-personal-empty">No assessment reports have been recorded for your linked children yet.</p>');
    renderRoleSection('Notifications', (data.notifications || []).length
        ? `<div class="home-role-list">${data.notifications.map(item => `<article class="home-role-row"><div><strong>${lmsEscape(item.title)}</strong><small>${lmsEscape(item.body)} · ${item.unreadChildren} child${item.unreadChildren === 1 ? '' : 'ren'} have not read this update</small></div></article>`).join('')}</div>`
        : '<p class="home-personal-empty">There are no unread announcements for your linked children.</p>');
}

async function renderTeacherHome(data) {
    const title = document.getElementById('home-recommendations-title');
    const note = document.getElementById('home-recommendations-note');
    const list = document.getElementById('home-personal-course-list');
    const stats = document.getElementById('home-personal-stats');
    const statsTitle = document.getElementById('home-learning-summary-title');
    if (statsTitle) statsTitle.textContent = 'Teacher overview';
    if (title) title.textContent = 'Assigned students';
    if (note) note.textContent = 'Students and course progress within your current assignments.';
    const students = data.students || [];
    const roster = data.studentRoster || [];
    const courses = data.courses || [];
    const progress = data.progress || [];
    const names = [...new Set(students.map(student => student.fullName))];
    if (list) list.innerHTML = names.length ? names.map(name => {
        const coursesForStudent = progress.filter(item => item.studentName === name);
        return `<article class="home-personal-course"><div><span class="home-personal-course-subject">Assigned student</span><h4>${lmsEscape(name)}</h4><p>${coursesForStudent.length ? coursesForStudent.map(course => `${lmsEscape(course.courseTitle)} · ${course.progressPercent}%`).join('<br>') : 'No enrolled course progress recorded yet.'}</p></div></article>`;
    }).join('') : '<p class="home-personal-empty">You do not have any student assignments yet.</p>';
    const activities = data.upcomingActivities || [];
    const tasks = data.pendingSupportTasks || [];
    if (stats) stats.innerHTML = [['Assigned students', students.length], ['Total students', roster.length], ['Courses', courses.length], ['Open support tasks', tasks.length]].map(([label, value]) => `<article class="home-personal-stat"><strong>${lmsEscape(value)}</strong><span>${lmsEscape(label)}</span></article>`).join('');

    const hubMetrics = document.getElementById('teacher-hub-metrics');
    if (hubMetrics) {
        hubMetrics.innerHTML = [
            ['Assigned Students', students.length, 'Your cohort'],
            ['All Learners', roster.length, 'Category A/B/C roster'],
            ['Courses', courses.length, `${courses.reduce((a, c) => a + (c.lessonCount || 0), 0)} total lessons`],
            ['Support Tasks', tasks.length, '72-hr SLA queue']
        ].map(([label, val, sub]) => `<div class="col-sm-6 col-xl-3"><div class="accessed-card bg-white h-100"><span class="small text-muted fw-semibold">${lmsEscape(label)}</span><div class="h3 fw-bold my-1">${lmsEscape(val)}</div><small class="text-muted">${lmsEscape(sub)}</small></div></div>`).join('');
    }

    const teacherActivityList = document.getElementById('spa-teacher-activity-chart');
    const teacherActivityTotal = document.getElementById('spa-teacher-activity-total');
    if (teacherActivityList) {
        const tAct = data.teacherActivity || [];
        const active = tAct.filter(x => (x.activityScore || 0) > 0);
        const avgScore = active.length ? Math.round(active.reduce((a, b) => a + b.activityScore, 0) / active.length) : 0;
        const totalAtt = tAct.reduce((a, b) => a + (b.attendanceMarkedCount || 0), 0);
        if (teacherActivityTotal) teacherActivityTotal.textContent = `${avgScore}% avg activity · ${totalAtt} attendance marked`;
        teacherActivityList.innerHTML = tAct.length
            ? tAct.map(item => {
                const label = new Date(`${item.date}T00:00:00`).toLocaleDateString([], { weekday: 'short' });
                return `<div class="weekly-activity-row"><span>${lmsEscape(label)}</span><progress max="100" value="${item.activityScore}"></progress><span>${item.activityScore}% · ${item.attendanceMarkedCount} att. · ${item.sessionsCount} sess.</span></div>`;
            }).join('')
            : '<p class="text-muted small mb-0">No recent teaching activity recorded yet.</p>';
    }

    const attDateInput = document.getElementById('spa-teacher-att-date');
    if (attDateInput && !attDateInput.value) {
        const now = new Date();
        attDateInput.value = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
    }

    const availableClasses = data.availableClasses || ['Class 6', 'Class 7', 'Class 8', 'Class 9', 'Class 10', 'Class 11', 'Class 12', 'UG / College'];
    const classChoices = availableClasses.filter(c => c !== 'All Classes');
    const rosterBody = document.getElementById('teacher-student-roster-body');
    const rosterFeedback = document.getElementById('teacher-roster-feedback');
    const renderRosterRows = (filterText = '') => {
        if (!rosterBody) return;
        const q = filterText.trim().toLowerCase();
        const filtered = roster.filter(s => !q || `${s.fullName} ${s.email} ${s.studentCode} ${s.classLevel} ${s.disability}`.toLowerCase().includes(q));
        rosterBody.innerHTML = filtered.length ? filtered.map(s => `<tr>
            <td><strong>${lmsEscape(s.fullName)}</strong><br><small class="text-muted">${lmsEscape(s.email)} · <code>${lmsEscape(s.studentCode)}</code></small><br><span class="status-chip in-review">${lmsEscape(s.disability)}</span></td>
            <td>
                <div class="d-flex align-items-center gap-1">
                    <select class="form-select form-select-sm" style="width:auto;" data-teacher-class-select="${lmsEscape(s.id)}" aria-label="Class for ${lmsEscape(s.fullName)}">
                        ${classChoices.map(c => `<option value="${lmsEscape(c)}"${s.classLevel === c ? ' selected' : ''}>${lmsEscape(c)}</option>`).join('')}
                    </select>
                    <button type="button" class="btn btn-sm btn-outline-primary" data-teacher-class-save="${lmsEscape(s.id)}">Save</button>
                </div>
            </td>
            <td><strong>${s.attendanceRatePercent ?? 100}%</strong><br><small class="text-muted">${s.attendancePresentCount ?? 0}/${s.attendanceTotalCount ?? 0} days · ${s.weeklyMinutes} min/wk</small></td>
            <td>
                <div class="d-flex align-items-center gap-1">
                    <select class="form-select form-select-sm" style="width:auto;" data-teacher-cat-select="${lmsEscape(s.id)}" aria-label="Category for ${lmsEscape(s.fullName)}">
                        <option value="A"${s.studentCategory === 'A' ? ' selected' : ''}>Category A</option>
                        <option value="B"${s.studentCategory === 'B' ? ' selected' : ''}>Category B</option>
                        <option value="C"${s.studentCategory === 'C' ? ' selected' : ''}>Category C</option>
                    </select>
                    <button type="button" class="btn btn-sm btn-primary" data-teacher-cat-save="${lmsEscape(s.id)}">Assign</button>
                </div>
            </td>
            <td>
                <div class="d-flex flex-wrap gap-1">
                    <button type="button" class="btn btn-sm ${s.todayStatus === 'Present' ? 'btn-success fw-bold' : 'btn-outline-success'}" data-teacher-att="${lmsEscape(s.id)}" data-att-status="Present">${s.todayStatus === 'Present' ? '✓ Present' : 'Present'}</button>
                    <button type="button" class="btn btn-sm ${s.todayStatus === 'Absent' ? 'btn-danger fw-bold' : 'btn-outline-danger'}" data-teacher-att="${lmsEscape(s.id)}" data-att-status="Absent">${s.todayStatus === 'Absent' ? '✕ Absent' : 'Absent'}</button>
                </div>
            </td>
            <td>
                <button type="button" class="btn btn-sm ${s.isAssignedToMe ? 'btn-success' : 'btn-outline-secondary'}" data-teacher-assign="${lmsEscape(s.id)}">
                    ${s.isAssignedToMe ? '✓ Assigned' : '+ Assign'}
                </button>
            </td>
        </tr>`).join('') : '<tr><td colspan="6" class="text-muted">No matching learners found.</td></tr>';

        rosterBody.querySelectorAll('[data-teacher-class-save]').forEach(btn => btn.addEventListener('click', async () => {
            const sid = btn.dataset.teacherClassSave;
            const sel = rosterBody.querySelector(`[data-teacher-class-select="${sid}"]`);
            if (!sel) return;
            try {
                const res = await lmsJson(`/api/learning/teacher/students/${sid}/class`, {
                    method: 'PUT',
                    body: JSON.stringify({ classLevel: sel.value })
                });
                const item = roster.find(x => x.id === sid);
                if (item) item.classLevel = res.classLevel;
                if (rosterFeedback) rosterFeedback.textContent = res.message || 'Class updated.';
            } catch (err) {
                if (rosterFeedback) rosterFeedback.textContent = err.message;
            }
        }));

        rosterBody.querySelectorAll('[data-teacher-cat-save]').forEach(btn => btn.addEventListener('click', async () => {
            const sid = btn.dataset.teacherCatSave;
            const sel = rosterBody.querySelector(`[data-teacher-cat-select="${sid}"]`);
            if (!sel) return;
            try {
                const res = await lmsJson(`/api/learning/teacher/students/${sid}/category`, {
                    method: 'PUT',
                    body: JSON.stringify({ studentCategory: sel.value })
                });
                const item = roster.find(x => x.id === sid);
                if (item) item.studentCategory = res.studentCategory;
                if (rosterFeedback) rosterFeedback.textContent = res.message || 'Category updated.';
            } catch (err) {
                if (rosterFeedback) rosterFeedback.textContent = err.message;
            }
        }));

        rosterBody.querySelectorAll('[data-teacher-att]').forEach(btn => btn.addEventListener('click', async () => {
            const sid = btn.dataset.teacherAtt;
            const status = btn.dataset.attStatus;
            const selClass = rosterBody.querySelector(`[data-teacher-class-select="${sid}"]`)?.value || 'Class 10';
            const dateVal = document.getElementById('spa-teacher-att-date')?.value;
            try {
                const res = await lmsJson('/api/learning/teacher/attendance', {
                    method: 'POST',
                    body: JSON.stringify({
                        studentUserId: sid,
                        classLevel: selClass,
                        attendanceDate: dateVal ? `${dateVal}T00:00:00` : new Date().toISOString(),
                        status
                    })
                });
                if (rosterFeedback) rosterFeedback.textContent = res.message || 'Attendance marked.';
                const refreshed = await lmsJson('/api/learning/teacher-home');
                await renderTeacherHome(refreshed);
            } catch (err) {
                if (rosterFeedback) rosterFeedback.textContent = err.message;
            }
        }));

        rosterBody.querySelectorAll('[data-teacher-assign]').forEach(btn => btn.addEventListener('click', async () => {
            const sid = btn.dataset.teacherAssign;
            try {
                const res = await lmsJson(`/api/learning/teacher/students/${sid}/assign`, { method: 'POST' });
                const refreshed = await lmsJson('/api/learning/teacher-home');
                await renderTeacherHome(refreshed);
                if (rosterFeedback) rosterFeedback.textContent = res.assigned ? 'Student added to your cohort.' : 'Student removed from your cohort.';
            } catch (err) {
                if (rosterFeedback) rosterFeedback.textContent = err.message;
            }
        }));
    };
    renderRosterRows(document.getElementById('spa-teacher-roster-search')?.value || '');
    const searchEl = document.getElementById('spa-teacher-roster-search');
    if (searchEl && !searchEl.dataset.bound) {
        searchEl.dataset.bound = '1';
        searchEl.addEventListener('input', () => renderRosterRows(searchEl.value));
    }

    const teacherCourseList = document.getElementById('teacher-course-list');
    if (teacherCourseList) {
        teacherCourseList.innerHTML = courses.length ? `<div class="row g-3">${courses.map(c => `<div class="col-md-6"><div class="accessed-card bg-white h-100"><div class="d-flex flex-wrap justify-content-between gap-1 mb-2"><span class="status-chip in-review">${lmsEscape(c.subject)}</span><span class="status-chip">${lmsEscape(c.targetClass || 'All Classes')}</span><span class="status-chip resolved">${c.isPublished ? 'Published' : 'Draft'}</span></div><h3 class="h6 fw-bold">${lmsEscape(c.title)}</h3><p class="small text-muted mb-2">${lmsEscape(c.description || '')}</p><small class="fw-semibold">${c.lessonCount} lessons · ${c.quizCount} quizzes · ${c.enrolledCount} enrolled</small></div></div>`).join('')}</div>` : '<p class="text-muted">No courses created yet.</p>';
    }

    renderRoleSection('Upcoming activities', activities.length
        ? `<div class="home-role-list">${activities.map(item => `<article class="home-role-row"><div><strong>${lmsEscape(item.title)}</strong><small>${new Date(item.startsAtUtc).toLocaleString()} · ${lmsEscape(item.studentName || item.type)}${item.accessNotes ? ` · ${lmsEscape(item.accessNotes)}` : ''}</small></div></article>`).join('')}</div>`
        : '<p class="home-personal-empty">No upcoming activities are scheduled for you or your assigned students.</p>');
    renderRoleSection('Pending support tasks', tasks.length
        ? `<div class="home-role-list">${tasks.map(item => `<article class="home-role-row"><div><strong>${lmsEscape(item.studentName)}</strong><small>Opened ${new Date(item.createdAt).toLocaleDateString()} · Support request #${lmsEscape(item.ticketId)}</small></div><span class="home-role-status">${lmsEscape(item.status)}</span></article>`).join('')}</div>`
        : '<p class="home-personal-empty">No open support requests are assigned to your students.</p>');
}

function markHomeLearningUnavailable() {
    const statsHost = document.getElementById('home-personal-stats');
    const recommendationsHost = document.getElementById('home-personal-course-list');
    if (statsHost) statsHost.innerHTML = '<p class="home-personal-empty">Learning information is temporarily unavailable.</p>';
    if (recommendationsHost) recommendationsHost.innerHTML = '<p class="home-personal-empty">Recommendations are temporarily unavailable.</p>';
}

async function loadPublicLandingHighlights() {
    const coursesHost = document.getElementById('landing-course-list');
    const resourcesHost = document.getElementById('landing-resource-list');
    if (!coursesHost || !resourcesHost) return;

    const courseRequest = fetch('/api/learning/courses?publicOnly=true', { credentials: 'same-origin' })
        .then(response => { if (!response.ok) throw new Error(`Courses request failed (${response.status}).`); return response.json(); })
        .then(courses => {
            coursesHost.innerHTML = courses.length ? courses.slice(0, 3).map((course, index) => `<article class="home-course-card"><span class="home-course-icon course-tone-${index + 1}" aria-hidden="true">${['✧', '◈', '⌘'][index % 3]}</span><span class="home-card-eyebrow">${lmsEscape(course.subject || 'Learning')}</span><h3>${lmsEscape(course.title)}</h3><p>${lmsEscape(course.description || 'Explore this accessible learning experience at your own pace.')}</p><div class="home-card-meta"><span>${course.lessons?.length ?? 0} lessons</span><span>${lmsEscape(course.subject || 'Open learning')}</span></div></article>`).join('') : '<p class="home-empty-state">There are no published courses yet. New learning opportunities will appear here.</p>';
        }).catch(error => { console.error('Published courses could not be loaded.', error); coursesHost.innerHTML = '<p class="home-empty-state">Courses are temporarily unavailable. Please check back soon.</p>'; });

    const resourceRequest = fetch('/api/learning/resources?page=1&pageSize=3&sort=recent&publicOnly=true', { credentials: 'same-origin' })
        .then(response => { if (!response.ok) throw new Error(`Resources request failed (${response.status}).`); return response.json(); })
        .then(page => {
            resourcesHost.innerHTML = page.items.length ? page.items.map((resource, index) => {
                const url = lmsSafeResourceUrl(resource.fileUrl);
                const action = url
                    ? `<a class="home-inline-link" href="${lmsEscape(url)}" target="_blank" rel="noopener noreferrer" data-landing-resource-open="${lmsEscape(resource.id)}" aria-label="Open ${lmsEscape(resource.title)} in a new tab">Open resource <span aria-hidden="true">→</span></a>`
                    : '';
                return `<article class="home-resource-card"><span class="home-resource-icon resource-tone-${index + 1}" aria-hidden="true">${['▤', '◉', '✦'][index % 3]}</span><div><span class="home-card-eyebrow">${lmsEscape(resource.type || 'Learning resource')}</span><h3>${lmsEscape(resource.title)}</h3><p>${lmsEscape(resource.description || 'An accessible resource for your learning journey.')}</p><span class="home-resource-subject">${lmsEscape(resource.subject || resource.category || 'Sadachar resource')}</span>${action}</div></article>`;
            }).join('') : '<p class="home-empty-state">There are no published resources yet. Accessible materials will appear here as they are added.</p>';
            resourcesHost.querySelectorAll('[data-landing-resource-open]').forEach(link => {
                link.addEventListener('click', () => lmsTrackResourceActivity(link.dataset.landingResourceOpen, 'resource-opened'));
            });
        }).catch(error => { console.error('Published resources could not be loaded.', error); resourcesHost.innerHTML = '<p class="home-empty-state">Resources are temporarily unavailable. Please check back soon.</p>'; });
    await Promise.all([courseRequest, resourceRequest]);
}

async function loadCurrentAccount() {
    try {
        const response = await fetch('/api/account/me', { credentials: 'same-origin' });
        if (response.status === 401) {
            applyCurrentAccount(null);
            return;
        }
        if (!response.ok) {
            throw new Error(`Account lookup failed with HTTP ${response.status}`);
        }

        const account = await response.json();
        applyCurrentAccount(account);
        const quizId = new URLSearchParams(window.location.search).get('quiz');
        if (quizId && account.role === 'Student' && /^[0-9a-f-]{36}$/i.test(quizId)) {
            try { navigateToScreen('screen-course-details'); await lmsStartQuiz(quizId); }
            catch (error) { const feedback = document.getElementById('quiz-feedback'); if (feedback) feedback.textContent = error.message; }
        }
    } catch (error) {
        console.error('Could not load the signed-in account.', error);
        const accountLink = document.getElementById('account-nav-link');
        if (accountLink) {
            accountLink.textContent = 'Account unavailable';
            accountLink.removeAttribute('href');
        }
    }
}

function applyCurrentAccount(user) {
    AccessEdState.currentUser = user;

    const roleMap = {
        Student: 'student',
        Parent: 'parent',
        Teacher: 'teacher',
        Teacher: 'teacher',
        Admin: 'admin',
        Admin: 'admin'
    };
    const role = user ? roleMap[user.role] : 'public';
    if (!role) {
        console.error('The signed-in account has an unsupported role.');
        return;
    }

    AccessEdState.currentRole = role;
    document.body.setAttribute('data-role', role);

    document.querySelectorAll('.sidebar-nav-item').forEach(item => {
        const roles = item.getAttribute('data-roles')?.split(',') || [];
        item.style.display = roles.includes(role) || (role !== 'public' && roles.includes('all')) ? 'block' : 'none';
    });

    const displayName = user?.fullName || 'Guest';
    const initials = displayName
        .split(/\s+/)
        .filter(Boolean)
        .slice(0, 2)
        .map(part => part[0].toLocaleUpperCase())
        .join('') || 'G';
    const roleLabel = user ? user.role : 'Not signed in';

    const canManageOwnSupportRequests = user && ['Student', 'Teacher'].includes(user.role);
    const grievanceForm = document.getElementById('portal-grievance-form');
    const supportFormColumn = grievanceForm?.closest('.col-lg-6');
    if (supportFormColumn) supportFormColumn.hidden = !canManageOwnSupportRequests;
    const supportHelpColumn = document.getElementById('support-help-column');
    if (supportHelpColumn) {
        supportHelpColumn.classList.toggle('col-lg-6', Boolean(canManageOwnSupportRequests));
        supportHelpColumn.classList.toggle('col-lg-12', !canManageOwnSupportRequests);
    }
    const supportPanel = document.getElementById('support-requests-panel');
    if (supportPanel) supportPanel.hidden = !user || !['Student', 'Teacher', 'Admin', 'Admin'].includes(user.role);
    const supportGuidance = document.getElementById('support-role-guidance');
    if (supportGuidance) {
        const guidanceByRole = {
            Guest: 'Sign in with a student or teacher account to submit and track support requests.',
            Parent: 'Use your family overview to follow your linked children’s learning. Students submit accessibility support requests from their own accounts.',
            Teacher: 'Use your teacher overview to coordinate support for assigned students. Students submit accessibility support requests from their own accounts.'
        };
        const guidance = guidanceByRole[user?.role || 'Guest'];
        supportGuidance.hidden = !guidance;
        supportGuidance.textContent = guidance || '';
    }
    const auditButton = document.getElementById('portal-trigger-sla');
    if (auditButton) auditButton.hidden = !user || !['Admin', 'Admin'].includes(user.role);
    const supportHeading = document.querySelector('#support-requests-panel h3');
    if (supportHeading && user && ['Admin', 'Admin'].includes(user.role)) supportHeading.textContent = 'Support requests and SLA status';
    const profileLearningCard = document.getElementById('profile-learning-card');
    if (profileLearningCard) profileLearningCard.hidden = !user || user.role !== 'Student';

    const nameElement = document.getElementById('sidebar-user-name');
    const roleElement = document.getElementById('sidebar-user-role');
    const avatarElement = document.getElementById('sidebar-user-avatar');
    if (nameElement) nameElement.textContent = displayName;
    if (roleElement) roleElement.textContent = roleLabel;
    if (avatarElement) {
        if (user?.profilePhotoUrl) {
            avatarElement.innerHTML = `<img src="${lmsEscape(user.profilePhotoUrl)}" alt="${lmsEscape(displayName)}" />`;
        } else {
            avatarElement.textContent = initials;
        }
    }

    const guestBanner = document.getElementById('profile-guest-banner');
    if (guestBanner) {
        guestBanner.hidden = Boolean(user);
        guestBanner.style.display = user ? 'none' : '';
    }

    const profileName = document.getElementById('profile-display-name');
    const profileEmailText = document.getElementById('profile-email-text');
    const profileRole = document.getElementById('profile-display-role');
    const profileAvatar = document.getElementById('profile-avatar');
    const profileAvatarImg = document.getElementById('profile-avatar-img');
    const profilePhotoRemove = document.getElementById('prof-photo-remove');
    const profileDisability = document.getElementById('profile-disability');
    const profileNameInput = document.getElementById('prof-name');
    const profileEmailInput = document.getElementById('prof-email');
    const profilePhoneInput = document.getElementById('prof-phone');
    const profileDisabilitySelect = document.getElementById('prof-disability');
    const profileCategoryWrap = document.getElementById('prof-category-wrap');
    const profileCategoryReadonly = document.getElementById('prof-category-readonly');
    const studentIdRow = document.getElementById('profile-student-id-row');
    const studentIdCode = document.getElementById('profile-student-id');
    const memberSinceEl = document.getElementById('profile-member-since');
    const downloadIdBtn = document.getElementById('profile-download-id');
    const statCourses = document.getElementById('profile-stat-courses');
    const statLessons = document.getElementById('profile-stat-lessons');
    const statCerts = document.getElementById('profile-stat-certs');

    if (profileName) profileName.textContent = displayName;
    if (profileEmailText) profileEmailText.textContent = user?.email || 'Not signed in';
    if (profileRole) profileRole.textContent = roleLabel;
    if (profileAvatar && profileAvatarImg) {
        if (user?.profilePhotoUrl) {
            profileAvatarImg.src = user.profilePhotoUrl;
            profileAvatarImg.hidden = false;
            profileAvatar.hidden = true;
        } else {
            profileAvatarImg.hidden = true;
            profileAvatarImg.removeAttribute('src');
            profileAvatar.hidden = false;
            profileAvatar.textContent = initials;
        }
    }
    if (profilePhotoRemove) profilePhotoRemove.hidden = !(user && user.profilePhotoUrl);
    if (profileDisability) profileDisability.textContent = user ? `${user.disability}${user.role === 'Student' && user.studentCategory ? ` · Cat ${user.studentCategory}` : ''}` : 'Accessibility needs not set';
    if (profileNameInput) profileNameInput.value = user?.fullName || '';
    if (profileEmailInput) profileEmailInput.value = user?.email || '';
    if (profilePhoneInput) profilePhoneInput.value = user?.phoneNumber || '';
    if (profileDisabilitySelect && user?.disabilityValue !== undefined) profileDisabilitySelect.value = String(user.disabilityValue);
    if (profileCategoryWrap) profileCategoryWrap.hidden = !user || user.role !== 'Student';
    if (profileCategoryReadonly && user?.studentCategory) profileCategoryReadonly.textContent = `Category ${user.studentCategory}`;
    if (studentIdRow) studentIdRow.hidden = !user || user.role !== 'Student';
    if (studentIdCode && user?.studentId) studentIdCode.textContent = user.studentId;
    if (downloadIdBtn) downloadIdBtn.hidden = !user || user.role !== 'Student';
    if (memberSinceEl) {
        memberSinceEl.textContent = user?.createdAtUtc
            ? new Date(user.createdAtUtc).toLocaleDateString(undefined, { year: 'numeric', month: 'short', day: 'numeric' })
            : '—';
    }
    if (statCourses) statCourses.textContent = String(user?.enrolledCourseCount ?? 0);
    if (statLessons) statLessons.textContent = String(user?.completedLessonsCount ?? 0);
    if (statCerts) statCerts.textContent = String(user?.earnedCertificateCount ?? 0);

    const personalized = document.getElementById('home-personalized');
    if (personalized) personalized.hidden = !user;
    const personalName = document.getElementById('home-personal-name');
    const personalRole = document.getElementById('home-personal-role');
    if (personalName) personalName.textContent = user?.fullName || '';
    if (personalRole) personalRole.textContent = user?.role || '';
    if (user) setHomeQuickActions(user.role);
    else {
        const actions = document.getElementById('home-quick-actions');
        const stats = document.getElementById('home-personal-stats');
        const recommendations = document.getElementById('home-personal-course-list');
        if (actions) actions.replaceChildren();
        if (stats) stats.replaceChildren();
        if (recommendations) recommendations.replaceChildren();
    }

    const dashboardHeading = document.getElementById('screen3-heading');
    if (dashboardHeading && user && role === 'student') {
        dashboardHeading.textContent = `Welcome, ${displayName}`;
    }

    const accountLink = document.getElementById('account-nav-link');
    if (accountLink) {
        if (user?.profilePhotoUrl) {
            accountLink.innerHTML = `<img src="${lmsEscape(user.profilePhotoUrl)}" alt="${lmsEscape(displayName)}" style="width:100%;height:100%;object-fit:cover;border-radius:50%;" />`;
        } else {
            accountLink.textContent = initials;
        }
        accountLink.setAttribute('aria-label', user ? `${displayName} · My account` : 'Sign in');
        accountLink.title = user ? `${displayName} · My account` : 'Sign in';
        accountLink.href = user ? '/Account/Profile' : '/Account/Login';
    }

    document.querySelectorAll('[data-auth-nav]').forEach(link => {
        link.hidden = link.dataset.authNav === 'authenticated' ? !user : Boolean(user);
    });
    document.querySelectorAll('#home-logout-token, #sidebar-logout-token, #header-logout-token').forEach(token => {
        token.value = lmsCsrfToken || '';
    });
    document.querySelectorAll('#home-hero-cta').forEach(link => {
        link.href = user ? '/Dashboard' : '#home-courses';
        if (user) link.dataset.homeWorkspace = 'true';
        else delete link.dataset.homeWorkspace;
        const span = link.querySelector('span');
        const label = link.id === 'home-hero-cta' ? (user ? 'Open your workspace' : 'Explore Courses') : (user ? 'Open workspace' : 'Get started');
        if (span) { link.firstChild.textContent = `${label} `; }
        else link.textContent = label;
    });
    const supportCta = document.getElementById('home-support-cta');
    if (supportCta) {
        supportCta.href = user ? '#open-support' : '/Account/Login?returnUrl=%2F%23support';
        const span = supportCta.querySelector('span');
        if (span) supportCta.firstChild.textContent = user ? 'Open support ' : 'Visit support ';
    }

    navigateToScreen('screen-landing');
    const applyHashScreen = () => {
        const requestedScreen = window.location.hash.slice(1);
        if (requestedScreen === 'support' && user) navigateToScreen('screen-support');
        else if (requestedScreen === 'screen-resources' || requestedScreen === 'screen-accessibility-settings' || requestedScreen === 'screen-tts-reader' || requestedScreen === 'screen-login') {
            navigateToScreen(requestedScreen);
        } else if (user && requestedScreen.startsWith('screen-') &&
            document.getElementById(requestedScreen)?.classList.contains('screen-view')) {
            navigateToScreen(requestedScreen);
        }
    };
    applyHashScreen();
    if (!window.__sadacharHashBound) {
        window.__sadacharHashBound = true;
        window.addEventListener('hashchange', () => {
            const hash = window.location.hash.slice(1);
            if (hash.startsWith('screen-') && document.getElementById(hash)?.classList.contains('screen-view')) {
                navigateToScreen(hash);
            }
        });
    }
}

function initScreenNavigation() {
    // Sidebar navigation clicks
    document.querySelectorAll('.sidebar-nav-item button, .sidebar-nav-item a').forEach(el => {
        el.addEventListener('click', (e) => {
            const parent = el.closest('.sidebar-nav-item');
            const targetScreen = parent.getAttribute('data-screen');
            if (!targetScreen && el.matches('a[href]')) return;
            e.preventDefault();
            if (targetScreen) navigateToScreen(targetScreen);
        });
    });

}

/* ==========================================================================
   Accessibility Engine
   ========================================================================== */

let sadacharVoiceRecognition = null;
let sadacharVisualAlertRegion = null;

function ensureVisualAlertRegion() {
    if (sadacharVisualAlertRegion) return sadacharVisualAlertRegion;
    const region = document.createElement('div');
    region.className = 'sadachar-visual-alert';
    region.setAttribute('role', 'status');
    region.setAttribute('aria-live', 'assertive');
    region.setAttribute('aria-atomic', 'true');
    region.hidden = true;
    document.body.appendChild(region);
    sadacharVisualAlertRegion = region;
    return region;
}

function showVisualAlert(message) {
    if (!AccessEdState.accessibility.visualAlerts) return;
    const region = ensureVisualAlertRegion();
    region.textContent = message;
    region.hidden = false;
    window.clearTimeout(region.dismissTimer);
    region.dismissTimer = window.setTimeout(() => { region.hidden = true; }, 6000);
}

function applyVisualAlertMode(enabled) {
    ensureVisualAlertRegion().hidden = !enabled;
}

function applyVoiceControlMode(enabled) {
    const status = document.getElementById('voice-control-status');
    if (!enabled) {
        sadacharVoiceRecognition?.stop();
        if (status) status.textContent = 'Voice navigation is off.';
        return;
    }

    const SpeechRecognition = window.SpeechRecognition || window.webkitSpeechRecognition;
    if (!SpeechRecognition) {
        if (status) status.textContent = 'Voice control is not supported by this browser.';
        return;
    }
    if (sadacharVoiceRecognition) {
        sadacharVoiceRecognition.start();
        if (status) status.textContent = 'Listening. Try: "open courses", "open profile", or "read page".';
        return;
    }

    sadacharVoiceRecognition = new SpeechRecognition();
    sadacharVoiceRecognition.continuous = true;
    sadacharVoiceRecognition.interimResults = false;
    sadacharVoiceRecognition.lang = 'en-IN';
    sadacharVoiceRecognition.onresult = event => {
        const phrase = event.results[event.results.length - 1][0].transcript.toLowerCase().trim();
        if (phrase.includes('course')) navigateToScreen('screen-resources');
        else if (phrase.includes('profile')) window.location.assign('/Account/Profile');
        else if (phrase.includes('dashboard') || phrase.includes('home')) navigateToScreen('screen-landing');
        else if (phrase.includes('read') || phrase.includes('reader')) window.SadacharReader?.readPage();
        else if (phrase.includes('support')) navigateToScreen('screen-support');
        showVisualAlert(`Voice command received: ${phrase}`);
    };
    sadacharVoiceRecognition.onerror = event => {
        if (status) status.textContent = event.error === 'not-allowed'
            ? 'Microphone permission is needed for voice navigation.'
            : 'Voice control could not understand that command.';
    };
    sadacharVoiceRecognition.onend = () => {
        if (AccessEdState.accessibility.voiceControl) {
            window.setTimeout(() => sadacharVoiceRecognition?.start(), 500);
        }
    };
    sadacharVoiceRecognition.start();
    if (status) status.textContent = 'Listening. Try: "open courses", "open profile", or "read page".';
}

function applyAccessibilitySettings(options = {}) {
    const a = AccessEdState.accessibility;
    a.theme = window.SadacharTheme?.normalize(a.theme) || 'light';
    window.SadacharReader?.setEnabled(a.readAloud);

    // Scale the document root so rem-based layouts, controls and content resize together.
    document.documentElement.style.fontSize = `${a.fontSize}%`;
    document.documentElement.style.setProperty('--font-scale', '100%');

    // Line spacing
    document.documentElement.style.setProperty('--line-height-base', a.lineSpacing);

    // Font family class
    document.body.classList.remove('font-dyslexia', 'font-mono');
    if (a.fontFamily === 'dyslexia') document.body.classList.add('font-dyslexia');
    if (a.fontFamily === 'mono') document.body.classList.add('font-mono');

    // Theme class
    if (window.SadacharTheme) {
        window.SadacharTheme.setTheme(a.theme, { persist: options.persistTheme !== false });
    } else {
        document.body.classList.remove('theme-light', 'theme-dark', 'theme-high-contrast');
        document.body.classList.add(a.theme === 'high-contrast' ? 'theme-high-contrast' : `theme-${a.theme}`);
    }
    const themeToggle = document.getElementById('quick-contrast-btn');
    if (themeToggle) {
        const isDark = a.theme === 'dark';
        themeToggle.setAttribute('aria-label', isDark ? 'Switch to light mode' : 'Switch to dark mode');
        themeToggle.setAttribute('aria-pressed', String(isDark));
        themeToggle.title = isDark ? 'Switch to light mode' : 'Switch to dark mode';
    }
    document.querySelectorAll('[data-theme-name]').forEach(btn => {
        btn.classList.toggle('active', btn.getAttribute('data-theme-name') === a.theme);
    });

    // Toggles
    document.body.classList.toggle('reduced-motion', a.reduceMotion);
    document.body.classList.toggle('underline-links', a.underlineLinks);
    document.body.classList.toggle('large-touch-targets', a.largeTargets);
    document.body.classList.toggle('visual-alerts-enabled', a.visualAlerts);
    document.body.classList.toggle('simple-language-mode', a.simpleLanguage);
    document.body.style.setProperty('--line-height-base', String(a.lineSpacing));
    applyVisualAlertMode(a.visualAlerts);
    applyVoiceControlMode(a.voiceControl);

    // Live preview element update
    const previewEl = document.getElementById('accessibility-live-preview');
    if (previewEl) {
        previewEl.style.fontSize = '1em';
        previewEl.style.lineHeight = a.lineSpacing;
        if (a.fontFamily === 'dyslexia') previewEl.style.fontFamily = 'var(--font-dyslexic)';
        else if (a.fontFamily === 'mono') previewEl.style.fontFamily = 'var(--font-mono)';
        else previewEl.style.fontFamily = 'var(--font-body)';
    }

    // Persist
    localStorage.setItem('accessed_settings', JSON.stringify(a));
    syncAccessibilityControls();
}

function syncAccessibilityControls() {
    const a = AccessEdState.accessibility;
    const size = document.getElementById('setting-text-size');
    if (size) size.value = String([90, 100, 125, 200].reduce((closest, option) =>
        Math.abs(option - a.fontSize) < Math.abs(closest - a.fontSize) ? option : closest, 100));
    document.querySelectorAll('[data-font-type]').forEach(button => {
        const selected = button.dataset.fontType === a.fontFamily;
        button.classList.toggle('active', selected);
        button.setAttribute('aria-pressed', String(selected));
    });
    document.querySelectorAll('[data-spacing-val]').forEach(button => {
        const selected = Number(button.dataset.spacingVal) === Number(a.lineSpacing);
        button.classList.toggle('active', selected);
        button.setAttribute('aria-pressed', String(selected));
    });
    document.querySelectorAll('[data-theme-name]').forEach(button => {
        const selected = button.dataset.themeName === a.theme;
        button.classList.toggle('active', selected);
        button.setAttribute('aria-pressed', String(selected));
    });
    const reduce = document.getElementById('toggle-reduce-motion'); if (reduce) reduce.checked = a.reduceMotion;
    const underline = document.getElementById('toggle-underline-links'); if (underline) underline.checked = a.underlineLinks;
    const largeTargets = document.getElementById('toggle-large-targets'); if (largeTargets) largeTargets.checked = a.largeTargets;
    const visualAlerts = document.getElementById('toggle-visual-alerts'); if (visualAlerts) visualAlerts.checked = a.visualAlerts;
    const simpleLanguage = document.getElementById('toggle-simple-language'); if (simpleLanguage) simpleLanguage.checked = a.simpleLanguage;
    const voiceControl = document.getElementById('toggle-voice-control'); if (voiceControl) voiceControl.checked = a.voiceControl;
    document.querySelectorAll('.profile-setting-row input[type="checkbox"]').forEach(input => {
        if (input.getAttribute('aria-label') === 'Dyslexia-friendly font') input.checked = a.fontFamily === 'dyslexia';
        if (input.getAttribute('aria-label') === 'High contrast mode') input.checked = a.theme === 'high-contrast';
        if (input.getAttribute('aria-label') === 'Read aloud tool') input.checked = a.readAloud;
        if (input.getAttribute('aria-label') === 'Reduce motion') input.checked = a.reduceMotion;
    });
}

function loadAccessibilitySettings() {
    const saved = localStorage.getItem('accessed_settings');
    if (saved) {
        try {
            AccessEdState.accessibility = Object.assign(AccessEdState.accessibility, JSON.parse(saved));
        } catch (e) {
            console.error('Failed to parse saved settings', e);
        }
    }
    const storedTheme = window.SadacharTheme?.getStoredTheme();
    AccessEdState.accessibility.theme = storedTheme
        || window.SadacharTheme?.getTheme()
        || window.SadacharTheme?.normalize(AccessEdState.accessibility.theme)
        || 'light';
    applyAccessibilitySettings({ persistTheme: false });
    document.querySelectorAll('[data-home-font-toggle]').forEach(button => button.setAttribute('aria-pressed', String(AccessEdState.accessibility.fontFamily === 'dyslexia')));
}

function initAccessibilityControls() {
    document.getElementById('setting-text-size')?.addEventListener('change', event => {
        AccessEdState.accessibility.fontSize = Number(event.target.value);
        applyAccessibilitySettings();
    });

    // Typeface Buttons
    document.querySelectorAll('[data-font-type]').forEach(btn => {
        btn.addEventListener('click', () => {
            document.querySelectorAll('[data-font-type]').forEach(b => b.classList.remove('active'));
            btn.classList.add('active');
            AccessEdState.accessibility.fontFamily = btn.getAttribute('data-font-type');
            applyAccessibilitySettings();
        });
    });

    // Spacing Buttons
    document.querySelectorAll('[data-spacing-val]').forEach(btn => {
        btn.addEventListener('click', () => {
            document.querySelectorAll('[data-spacing-val]').forEach(b => b.classList.remove('active'));
            btn.classList.add('active');
            AccessEdState.accessibility.lineSpacing = parseFloat(btn.getAttribute('data-spacing-val'));
            applyAccessibilitySettings();
        });
    });

    // Theme Buttons
    document.querySelectorAll('[data-theme-name]').forEach(btn => {
        btn.addEventListener('click', () => {
            document.querySelectorAll('[data-theme-name]').forEach(b => b.classList.remove('active'));
            btn.classList.add('active');
            AccessEdState.accessibility.theme = btn.getAttribute('data-theme-name');
            applyAccessibilitySettings();
        });
    });

    // Toggle Checks
    document.getElementById('toggle-reduce-motion')?.addEventListener('change', (e) => {
        AccessEdState.accessibility.reduceMotion = e.target.checked;
        applyAccessibilitySettings();
    });

    document.getElementById('toggle-underline-links')?.addEventListener('change', (e) => {
        AccessEdState.accessibility.underlineLinks = e.target.checked;
        applyAccessibilitySettings();
    });

    document.getElementById('toggle-large-targets')?.addEventListener('change', (e) => {
        AccessEdState.accessibility.largeTargets = e.target.checked;
        applyAccessibilitySettings();
    });
    document.getElementById('toggle-visual-alerts')?.addEventListener('change', (e) => {
        AccessEdState.accessibility.visualAlerts = e.target.checked;
        applyAccessibilitySettings();
        if (e.target.checked) showVisualAlert('Visual alerts are now enabled.');
    });
    document.getElementById('toggle-simple-language')?.addEventListener('change', (e) => {
        AccessEdState.accessibility.simpleLanguage = e.target.checked;
        applyAccessibilitySettings();
    });
    document.getElementById('toggle-voice-control')?.addEventListener('change', (e) => {
        AccessEdState.accessibility.voiceControl = e.target.checked;
        applyAccessibilitySettings();
    });

    // Quick Font Size Buttons
    document.getElementById('quick-font-decrease')?.addEventListener('click', () => {
        const sizes = [90, 100, 125, 200];
        const current = sizes.findIndex(size => size >= AccessEdState.accessibility.fontSize);
        AccessEdState.accessibility.fontSize = sizes[Math.max(0, (current < 0 ? sizes.length - 1 : current) - 1)];
        applyAccessibilitySettings();
    });

    document.getElementById('quick-font-increase')?.addEventListener('click', () => {
        const sizes = [90, 100, 125, 200];
        const current = sizes.findIndex(size => size >= AccessEdState.accessibility.fontSize);
        AccessEdState.accessibility.fontSize = sizes[Math.min(sizes.length - 1, (current < 0 ? sizes.length - 1 : current) + 1)];
        applyAccessibilitySettings();
    });

    document.getElementById('quick-font-reset')?.addEventListener('click', () => {
        AccessEdState.accessibility.fontSize = 100;
        applyAccessibilitySettings();
    });

    document.getElementById('accessibility-reset')?.addEventListener('click', () => {
        AccessEdState.accessibility = { fontSize: 100, fontFamily: 'default', theme: 'light', lineSpacing: 1.6,
            reduceMotion: false, underlineLinks: false, readAloud: true, largeTargets: false,
            visualAlerts: false, simpleLanguage: false, voiceControl: false };
        applyAccessibilitySettings();
        const feedback = document.getElementById('accessibility-settings-feedback');
        if (feedback) feedback.textContent = 'Default settings restored. Saving to your account…';
    });
}

/* ==========================================================================
   Text-to-Speech Karaoke Engine
   ========================================================================== */

function initSpeechSynthesis() {
    if (!window.SadacharReader?.isAvailable()) {
        setSpeechStatus('Read aloud is unavailable because this browser does not support speech synthesis.');
        return;
    }
    setReaderContent(extractReadablePageText(), 'current page');
    window.addEventListener('keydown', event => {
        const target = event.target;
        if (!['screen-tts-reader', 'screen-course-details'].includes(AccessEdState.currentScreen) ||
            /^(INPUT|TEXTAREA|SELECT|BUTTON)$/.test(target.tagName) || target.closest('a,[role="button"]') || target.isContentEditable) return;
        if (event.code === 'Space') { event.preventDefault(); toggleSpeech(); }
        else if (event.code === 'ArrowRight') document.getElementById('tts-next-btn')?.click();
        else if (event.code === 'ArrowLeft') document.getElementById('tts-prev-btn')?.click();
    });
}

function setSpeechStatus(message) {
    const status = document.getElementById('tts-status');
    if (status) status.textContent = message || '';
}
function setReaderContent(text, source) { window.SadacharReader?.setText(text, source); }
function readSelectedText() { window.SadacharReader?.readSelection(); }
function extractReadablePageText() {
    const active = document.querySelector('.screen-view.active');
    if (!active) return '';
    const clone = active.cloneNode(true);
    clone.querySelectorAll('nav, header, aside, button, input, select, textarea, script, style, [aria-hidden="true"], .learning-catalog-controls, #karaoke-reader-text, #tts-status').forEach(e => e.remove());
    return clone.innerText || clone.textContent || '';
}
function toggleSpeech() { window.SadacharReader?.toggle(); }
function speakCurrentSentence() { window.SadacharReader?.play(); }
function pauseSpeech() { window.SadacharReader?.pause(); }
function resumeSpeech() { window.SadacharReader?.resume(); }
function stopSpeech(resetPosition = true) { window.SadacharReader?.stop(resetPosition ? 'Reading stopped.' : ''); }
function highlightSentence(idx) {
    document.querySelectorAll('.reader-sentence').forEach((span, index) => span.classList.toggle('active', index === idx));
}

/* ==========================================================================
   Kanban Board Interactive Statuses
   ========================================================================== */

function initKanbanBoard() {
    document.querySelectorAll('.kanban-card').forEach(card => {
        card.addEventListener('click', () => {
            const currentCol = card.closest('.kanban-column').getAttribute('data-status');
            let nextCol = 'in-review';
            if (currentCol === 'in-review') nextCol = 'resolved';
            else if (currentCol === 'resolved') nextCol = 'open';

            const targetColumn = document.querySelector(`.kanban-column[data-status="${nextCol}"] .kanban-cards-container`);
            if (targetColumn) {
                targetColumn.appendChild(card);
                updateKanbanCounters();
            }
        });
    });
}

function updateKanbanCounters() {
    document.querySelectorAll('.kanban-column').forEach(col => {
        const count = col.querySelectorAll('.kanban-card').length;
        const badge = col.querySelector('.column-count');
        if (badge) badge.innerText = count;
    });
}

/* ==========================================================================
   Backend API Integrations (Compliance, Grievances & Conduct)
   ========================================================================== */

function initApiInteractions() {
    // Submit a grievance and any private supporting attachments.
    const grievanceForm = document.getElementById('portal-grievance-form');
    grievanceForm?.addEventListener('submit', async event => {
        event.preventDefault();
        const feedback = document.getElementById('grievance-form-feedback');
        const button = document.getElementById('portal-grievance-submit');
        const files = [...(document.getElementById('portal-grievance-files')?.files || [])];
        const maxBytes = 10 * 1024 * 1024;
        const allowed = /\.(pdf|png|jpe?g|docx?|txt)$/i;
        if (files.length > 5) { feedback.textContent = 'Choose no more than five attachments.'; return; }
        if (files.some(file => file.size > maxBytes) || files.reduce((sum, file) => sum + file.size, 0) > 50 * 1024 * 1024) {
            feedback.textContent = 'Each attachment must be 10 MB or smaller, with a combined limit of 50 MB.';
            return;
        }
        if (files.some(file => !allowed.test(file.name))) { feedback.textContent = 'Choose PDF, PNG, JPG, DOC, DOCX or TXT attachments.'; return; }

        button.disabled = true;
        feedback.textContent = 'Submitting your grievance...';
        try {
            const response = await lmsFetch('/api/governance/grievance/submit', { method: 'POST', body: new FormData(grievanceForm) });
            if (!response.ok) {
                const body = await response.text();
                let problem = null;
                try { problem = body ? JSON.parse(body) : null; } catch { problem = null; }
                const validationMessage = Object.values(problem?.errors || {}).flat()[0];
                throw new Error(problem?.message || problem?.Message || validationMessage || 'The grievance could not be submitted. Please try again.');
            }
            const ticket = await response.json();
            grievanceForm.reset();
            feedback.textContent = `Grievance submitted. Ticket ${ticket.ticketId} was created at ${new Date(ticket.createdAt).toLocaleString()}. Your 72-hour deadline is ${new Date(ticket.slaExpiryDateTime).toLocaleString()}.`;
            await loadGrievanceTable();
            if (typeof lmsLoadDashboard === 'function') lmsLoadDashboard();
        } catch (error) {
            feedback.textContent = error.message || 'Could not reach Sadaachar. Your grievance was not submitted.';
        } finally {
            button.disabled = false;
        }
    });

    // 2. Trigger SLA Check Button
    document.getElementById('portal-trigger-sla')?.addEventListener('click', async () => {
        try {
            const res = await lmsFetch('/api/governance/grievance/trigger-sla-check', { method: 'POST' });
            const data = await res.json();
            alert(`SLA Scan Completed: ${data.ticketsEscalated} overdue tickets escalated to Ombudsman.`);
            loadGrievanceTable();
        } catch (err) {
            alert('Could not run the SLA review. Please verify your administrator access and try again.');
        }
    });

    // 3. Compliance Evaluator in Screen 11
    const evalForm = document.getElementById('portal-compliance-form');
    if (evalForm) {
        evalForm.addEventListener('submit', async (e) => {
            e.preventDefault();
            const payload = {
                materialId: document.getElementById('eval-material-id').value,
                materialTitle: document.getElementById('eval-material-title').value,
                colorContrastScore: parseFloat(document.getElementById('eval-contrast').value),
                altTextScore: parseFloat(document.getElementById('eval-alt').value),
                keyboardNavigabilityScore: parseFloat(document.getElementById('eval-nav').value),
                screenReaderAriaScore: parseFloat(document.getElementById('eval-aria').value),
                remarks: "Submitted via Sadachar Portal"
            };

            try {
                const res = await lmsFetch('/api/compliance/evaluate', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify(payload)
                });
                const data = await res.json();
                alert(`Audit complete! WCAG 2.2 Score: ${data.wcagScore}% (${data.complianceStatusSummary})`);
            } catch (err) {
                alert('Could not submit the compliance audit. Please try again.');
            }
        });
    }

    // Export the saved audit history from the compliance API.
    document.getElementById('export-report-csv')?.addEventListener('click', async () => {
        const response = await lmsFetch('/api/compliance/all');
        if (!response.ok) { alert('Could not export the saved audit history.'); return; }
        const logs = await response.json();
        const cell = value => `"${String(value ?? '').replaceAll('"', '""')}"`;
        const rows = [['Material', 'WCAG Score', 'Status', 'Audited At'], ...logs.map(log => [log.materialTitle, log.wcagScore, log.complianceStatusSummary, log.auditedAt])];
        const blob = new Blob([rows.map(row => row.map(cell).join(',')).join('\r\n')], { type: 'text/csv;charset=utf-8' });
        const link = document.createElement('a');
        link.href = URL.createObjectURL(blob);
        link.download = 'Sadachar_Compliance_Audit_Report.csv';
        document.body.appendChild(link);
        link.click();
        link.remove();
        URL.revokeObjectURL(link.href);
    });

    // Initial load and persistent deadline / update checks while the portal is open.
    initGrievanceListControls();
    startGrievanceRefreshers();
    loadGrievanceTable();
}

let grievanceLoading = false;
let grievancePollTimer = null;
let grievanceCountdownTimer = null;
let grievanceServerClockOffsetMs = 0;
const grievanceLatestUpdates = new Map();

function grievanceDateTime(value) {
    const date = new Date(value);
    return Number.isNaN(date.getTime()) ? 'Time unavailable' : date.toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' });
}

function grievanceStatusLabel(ticket) {
    if (ticket.statusLabel) return ticket.statusLabel;
    return ({ 1: 'Submitted', 2: 'In Progress', 3: 'Under Review', 4: 'Resolved', 5: 'Under Review', 6: 'Rejected' })[Number(ticket.status)] || 'Submitted';
}

function updateGrievanceCountdowns() {
    const now = Date.now() + grievanceServerClockOffsetMs;
    document.querySelectorAll('[data-sla-deadline]').forEach(element => {
        if (element.dataset.slaClosed === 'true') { element.textContent = 'Closed'; return; }
        const deadline = new Date(element.dataset.slaDeadline).getTime();
        if (!Number.isFinite(deadline)) { element.textContent = 'Deadline unavailable'; return; }
        const difference = deadline - now;
        const minutes = Math.floor(Math.abs(difference) / 60000);
        const days = Math.floor(minutes / 1440);
        const hours = Math.floor((minutes % 1440) / 60);
        const remainder = minutes % 60;
        const duration = days ? `${days}d ${hours}h` : hours ? `${hours}h ${remainder}m` : `${remainder}m`;
        if (difference <= 0) {
            element.textContent = `Overdue by ${duration}`;
            element.closest('.grievance-ticket-card')?.classList.add('is-overdue');
        } else {
            element.textContent = `${duration} remaining`;
            element.closest('.grievance-ticket-card')?.classList.remove('is-overdue');
        }
    });
}

function startGrievanceRefreshers() {
    if (!grievanceCountdownTimer) grievanceCountdownTimer = window.setInterval(updateGrievanceCountdowns, 30000);
    if (!grievancePollTimer) grievancePollTimer = window.setInterval(() => {
        if (AccessEdState.currentScreen === 'screen-support' && !document.hidden) loadGrievanceTable({ silent: true });
    }, 30000);
}

function initGrievanceListControls() {
    document.getElementById('portal-refresh-grievances')?.addEventListener('click', () => loadGrievanceTable());
    document.getElementById('admin-ticket-list')?.addEventListener('click', event => {
        const button = event.target.closest('[data-open-support-ticket]');
        if (!button) return;
        navigateToScreen('screen-support');
        document.querySelector(`[data-ticket-card="${CSS.escape(button.dataset.openSupportTicket)}"]`)?.scrollIntoView({ block: 'center' });
    });
    document.getElementById('grievance-ticket-list')?.addEventListener('click', async event => {
        const markRead = event.target.closest('[data-mark-updates]');
        const openTicket = event.target.closest('[data-open-support-ticket]');
        if (markRead) {
            markRead.disabled = true;
            try {
                const response = await lmsFetch(`/api/governance/grievance/${markRead.dataset.markUpdates}/updates/read`, { method: 'POST' });
                if (!response.ok) throw new Error('The update could not be marked as read.');
                await loadGrievanceTable({ silent: true });
            } catch (error) {
                markRead.disabled = false;
                const status = document.getElementById('support-notification-status');
                if (status) status.textContent = error.message;
            }
        } else if (openTicket) {
            navigateToScreen('screen-support');
            document.querySelector(`[data-ticket-card="${CSS.escape(openTicket.dataset.openSupportTicket)}"]`)?.scrollIntoView({ block: 'center' });
        }
    });
    document.getElementById('grievance-ticket-list')?.addEventListener('submit', async event => {
        const form = event.target.closest('[data-grievance-status-form]');
        if (!form) return;
        event.preventDefault();
        const button = form.querySelector('button[type="submit"]');
        const feedback = form.querySelector('[data-status-feedback]');
        button.disabled = true;
        feedback.textContent = 'Saving ticket update...';
        try {
            const ticketId = form.dataset.grievanceStatusForm;
            const status = Number(form.elements.status.value);
            const message = form.elements.response.value.trim();
            await lmsJson(`/api/governance/grievance/${ticketId}/status`, {
                method: 'PUT',
                body: JSON.stringify({ status, resolutionNotes: [4, 6].includes(status) ? message : null, message })
            });
            await loadGrievanceTable({ silent: true });
            const notification = document.getElementById('support-notification-status');
            if (notification) notification.textContent = `Ticket ${ticketId} was updated.`;
        } catch (error) {
            button.disabled = false;
            feedback.textContent = error.message || 'The update could not be saved.';
        }
    });
}

function renderGrievanceTicket(ticket, role) {
    const ticketId = String(ticket.ticketId || '');
    const statusCode = Number(ticket.status);
    const statusLabel = grievanceStatusLabel(ticket);
    const statusClass = ({ Submitted: 'submitted', 'Under Review': 'review', 'In Progress': 'progress', Resolved: 'resolved', Rejected: 'rejected' })[statusLabel] || 'submitted';
    const terminal = statusCode === 4 || statusCode === 6;
    const deadline = new Date(ticket.slaExpiryDateTime);
    const overdue = !terminal && (ticket.isSlaBreached || deadline.getTime() <= Date.now() + grievanceServerClockOffsetMs);
    const updates = Array.isArray(ticket.updates) ? ticket.updates : [];
    const attachments = Array.isArray(ticket.attachments) ? ticket.attachments : [];
    const unread = updates.filter(update => update.isUnread);
    const updateMarkup = updates.length ? updates.map(update => `<li class="grievance-timeline-entry"><span class="grievance-timeline-marker" aria-hidden="true"></span><div><div class="grievance-update-heading"><strong>${lmsEscape(update.statusLabel || 'Update')}</strong><time datetime="${lmsEscape(update.createdAtUtc)}">${lmsEscape(grievanceDateTime(update.createdAtUtc))}</time></div><p>${lmsEscape(update.message)}</p>${update.actorName ? `<small>${lmsEscape(update.actorName)}</small>` : ''}</div></li>`).join('') : '<li class="grievance-history-empty">No responses have been recorded yet.</li>';
    const attachmentMarkup = attachments.length ? `<section class="grievance-attachments" aria-label="Supporting attachments"><h4>Attachments</h4><ul>${attachments.map(file => `<li><a href="${lmsEscape(file.downloadUrl)}" download>${lmsEscape(file.fileName)}</a><span>${Math.max(1, Math.round(Number(file.sizeBytes || 0) / 1024))} KB</span></li>`).join('')}</ul></section>` : '';
    const oldResolution = ticket.resolutionNotes && !updates.some(update => update.message === ticket.resolutionNotes) ? `<div class="grievance-resolution"><strong>Resolution remarks</strong><p>${lmsEscape(ticket.resolutionNotes)}</p></div>` : '';
    const canManage = role === 'Admin';
    const selectedStatus = statusCode === 3 ? 5 : statusCode;
    const staffControls = canManage ? `<form class="grievance-staff-update" data-grievance-status-form="${lmsEscape(ticketId)}"><label for="ticket-status-${lmsEscape(ticketId)}">Update status</label><select id="ticket-status-${lmsEscape(ticketId)}" name="status" class="accessed-select"><option value="1" ${selectedStatus === 1 ? 'selected' : ''}>Submitted</option><option value="5" ${selectedStatus === 5 ? 'selected' : ''}>Under Review</option><option value="2" ${selectedStatus === 2 ? 'selected' : ''}>In Progress</option><option value="4" ${selectedStatus === 4 ? 'selected' : ''}>Resolved</option><option value="6" ${selectedStatus === 6 ? 'selected' : ''}>Rejected</option></select><label for="ticket-response-${lmsEscape(ticketId)}">Response or resolution remarks</label><textarea id="ticket-response-${lmsEscape(ticketId)}" name="response" class="accessed-textarea" maxlength="2000" rows="3"></textarea><p class="support-feedback" data-status-feedback role="status"></p><button class="btn-accessed-secondary" type="submit">Save status and response</button></form>` : '';
    const unreadMarkup = unread.length ? `<span class="grievance-new-update">${unread.length} new ${unread.length === 1 ? 'update' : 'updates'}</span>` : '';
    const markReadMarkup = unread.length && ticket.studentId === AccessEdState.currentUser?.id ? `<button type="button" class="grievance-mark-read" data-mark-updates="${lmsEscape(ticketId)}">Mark updates as read</button>` : '';
    return `<article role="listitem" class="grievance-ticket-card${overdue ? ' is-overdue' : ''}" data-ticket-card="${lmsEscape(ticketId)}" aria-labelledby="ticket-heading-${lmsEscape(ticketId)}"><div class="grievance-ticket-top"><div><span class="grievance-ticket-id">Ticket ${lmsEscape(ticketId)}</span><h3 id="ticket-heading-${lmsEscape(ticketId)}">${lmsEscape(ticket.subject || 'Support request')}</h3></div><span class="grievance-status-pill status-${statusClass}">${lmsEscape(statusLabel)}</span></div><p class="grievance-ticket-category">${lmsEscape(ticket.category || 'Other')}</p><p class="grievance-ticket-description">${lmsEscape(ticket.issueDescription)}</p><dl class="grievance-ticket-meta"><div><dt>Submitted</dt><dd><time datetime="${lmsEscape(ticket.createdAt)}">${lmsEscape(grievanceDateTime(ticket.createdAt))}</time></dd></div><div><dt>72-hour deadline</dt><dd><time datetime="${lmsEscape(ticket.slaExpiryDateTime)}">${lmsEscape(grievanceDateTime(ticket.slaExpiryDateTime))}</time></dd></div><div><dt>Time remaining</dt><dd><strong class="grievance-countdown" data-sla-deadline="${lmsEscape(ticket.slaExpiryDateTime)}" data-sla-closed="${terminal}">${terminal ? 'Closed' : overdue ? 'Overdue' : 'Calculating?'}</strong></dd></div></dl>${overdue ? '<p class="grievance-overdue-alert" role="status">Overdue: the 72-hour deadline has passed. This ticket remains open until staff records an outcome.</p>' : ''}${ticket.escalatedAt ? `<p class="grievance-escalation-note">Escalated for review on ${lmsEscape(grievanceDateTime(ticket.escalatedAt))}.</p>` : ''}${attachmentMarkup}<details class="grievance-history"><summary>Responses and resolution history ${unreadMarkup}</summary><ol class="grievance-timeline">${updateMarkup}</ol>${oldResolution}</details>${markReadMarkup}${staffControls}</article>`;
}

async function loadGrievanceTable(options = {}) {
    const ticketList = document.getElementById('grievance-ticket-list');
    const adminBody = document.getElementById('admin-ticket-list');
    if (!ticketList && !adminBody) return;
    const role = AccessEdState.currentUser?.role;
    if (!role || !['Student', 'Teacher', 'Admin', 'Admin'].includes(role)) {
        if (ticketList) ticketList.innerHTML = '<p class="grievance-history-empty">Sign in with a student account to view grievance history.</p>';
        if (adminBody) adminBody.innerHTML = '<tr><td colspan="6">Sign in with an authorized staff account to view support tickets.</td></tr>';
        return;
    }
    if (grievanceLoading) return;
    grievanceLoading = true;
    try {
        const response = await lmsFetch('/api/governance/grievances');
        if (!response.ok) throw new Error('Grievance history is unavailable. Please refresh and try again.');
        const tickets = await response.json();
        if (tickets.length && tickets[0].serverTimeUtc) grievanceServerClockOffsetMs = new Date(tickets[0].serverTimeUtc).getTime() - Date.now();
        const notification = document.getElementById('support-notification-status');
        let newUpdateMessage = '';
        tickets.forEach(ticket => {
            const latest = ticket.updates?.at(-1);
            const lastKnown = grievanceLatestUpdates.get(ticket.ticketId);
            if (lastKnown && latest && latest.id !== lastKnown && latest.isUnread)
                newUpdateMessage = `New ${latest.statusLabel || 'support'} update on ticket ${ticket.ticketId}: ${latest.message}`;
            if (latest) grievanceLatestUpdates.set(ticket.ticketId, latest.id);
        });
        if (newUpdateMessage && notification) notification.textContent = newUpdateMessage;
        const openCount = tickets.filter(ticket => ![4, 6].includes(Number(ticket.status))).length;
        const overdueCount = tickets.filter(ticket => ![4, 6].includes(Number(ticket.status)) && (ticket.isSlaBreached || new Date(ticket.slaExpiryDateTime).getTime() <= Date.now() + grievanceServerClockOffsetMs)).length;
        const unreadCount = tickets.reduce((sum, ticket) => sum + (ticket.updates || []).filter(update => update.isUnread).length, 0);
        const openNode = document.getElementById('support-open-count'); if (openNode) openNode.textContent = String(openCount);
        const overdueNode = document.getElementById('support-overdue-count'); if (overdueNode) overdueNode.textContent = String(overdueCount);
        const unreadNode = document.getElementById('support-unread-count'); if (unreadNode) unreadNode.textContent = String(unreadCount);

        if (ticketList) {
            ticketList.innerHTML = tickets.length ? tickets.map(ticket => renderGrievanceTicket(ticket, role)).join('') : '<div class="grievance-history-empty"><h3>No grievances submitted</h3><p>When you submit a request, its ticket ID, status and 72-hour deadline will appear here.</p></div>';
            updateGrievanceCountdowns();
        }
        if (adminBody) {
            const statusLabels = { 1: 'Submitted', 2: 'In Progress', 3: 'Under Review', 4: 'Resolved', 5: 'Under Review', 6: 'Rejected' };
            adminBody.innerHTML = tickets.length ? tickets.map(ticket => `<tr><td>${lmsEscape(ticket.ticketId)}</td><td>${lmsEscape(ticket.studentId)}</td><td>${lmsEscape(ticket.subject || ticket.issueDescription)}</td><td>${lmsEscape(statusLabels[Number(ticket.status)] || ticket.statusLabel)}</td><td>${lmsEscape(grievanceDateTime(ticket.slaExpiryDateTime))}${ticket.isSlaBreached ? '<strong class="admin-ticket-overdue">Overdue</strong>' : ''}</td><td><button type="button" class="course-secondary" data-open-support-ticket="${lmsEscape(ticket.ticketId)}">Open ticket</button></td></tr>`).join('') : '<tr><td colspan="6">No support tickets have been submitted.</td></tr>';
        }
    } catch (error) {
        if (!options.silent) {
            if (ticketList) ticketList.innerHTML = `<p class="grievance-history-empty" role="status">${lmsEscape(error.message)}</p>`;
            if (adminBody) adminBody.innerHTML = `<tr><td colspan="6">${lmsEscape(error.message)}</td></tr>`;
        }
    } finally {
        grievanceLoading = false;
    }
}

/* Authenticated LMS screens: all learner values are read from the database APIs. */
let lmsCsrfToken = null;
let lmsPage = 1;
let lmsPageCount = 1;
let activeLesson = null;
let activeVideo = null;
let learningTimer = null;
let learningTickStartedAt = null;
let activeYouTubeWatchStart = null;
let preferenceSaveTimer = null;
let lmsControlsReady = false;

const lmsEscape = value => String(value ?? '').replace(/[&<>"']/g, char => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[char]));
function lmsFlushLearningTime(useKeepalive = false) {
    if (!activeLesson || !learningTickStartedAt || AccessEdState.currentUser?.role !== 'Student') return;
    const elapsedSeconds = Math.round((Date.now() - learningTickStartedAt) / 1000);
    learningTickStartedAt = document.hidden ? null : Date.now();
    if (elapsedSeconds < 2) return;
    const payload = JSON.stringify({
        lessonId: activeLesson.id,
        type: activeVideo ? 'video' : 'lesson',
        progressSeconds: Math.min(86400, elapsedSeconds),
        mediaPositionSeconds: activeVideo ? Math.floor(activeVideo.currentTime || 0) : null,
        isCompleted: false
    });
    if (useKeepalive && lmsCsrfToken) {
        fetch('/api/learning/activities', {
            method: 'POST',
            credentials: 'same-origin',
            keepalive: true,
            headers: { 'Content-Type': 'application/json', RequestVerificationToken: lmsCsrfToken },
            body: payload
        }).catch(() => {});
        return;
    }
    lmsJson('/api/learning/activities', { method: 'POST', body: payload })
        .then(() => lmsLoadDashboard().catch(() => {}))
        .catch(console.error);
}
function stopLearningTimer(useKeepalive = false) {
    lmsFlushLearningTime(useKeepalive);
    if (learningTimer) clearInterval(learningTimer);
    learningTimer = null;
    learningTickStartedAt = null;
}
function startLearningTimer() {
    if (learningTimer || !activeLesson || document.hidden || (activeVideo && activeVideo.paused)) return;
    learningTickStartedAt = Date.now();
    learningTimer = setInterval(() => lmsFlushLearningTime(false), 15000);
}
const lmsFetch = async (url, options = {}) => {
    const method = (options.method || 'GET').toUpperCase();
    const headers = new Headers(options.headers || {});
    if (!lmsCsrfToken && !['GET', 'HEAD', 'OPTIONS'].includes(method)) {
        const tokenResponse = await fetch('/api/account/csrf', { credentials: 'same-origin' });
        if (tokenResponse.ok) lmsCsrfToken = (await tokenResponse.json()).requestToken;
    }
    if (lmsCsrfToken && !['GET', 'HEAD', 'OPTIONS'].includes(method)) headers.set('RequestVerificationToken', lmsCsrfToken);
    if (options.body && !(options.body instanceof FormData) && !headers.has('Content-Type')) headers.set('Content-Type', 'application/json');
    return fetch(url, { ...options, method, headers, credentials: 'same-origin' });
};

async function lmsJson(url, options) {
    const response = await lmsFetch(url, options);
    if (!response.ok) {
        if (response.status === 401) throw new Error('Please sign in to use this feature.');
        const body = await response.text();
        let problem = null;
        try { problem = body ? JSON.parse(body) : null; } catch { problem = null; }
        throw new Error(problem?.message || problem?.title || `Request failed (${response.status}).`);
    }
    if (response.status === 204) return null;
    const body = await response.text();
    if (!body.trim()) return null;
    const contentType = response.headers.get('content-type') || '';
    if (!contentType.includes('json')) return body;
    try { return JSON.parse(body); } catch { throw new Error('The server returned invalid JSON. Please try again.'); }
}

async function lmsBoot() {
    try {
        const tokenResponse = await fetch('/api/account/csrf', { credentials: 'same-origin' });
        if (tokenResponse.ok) lmsCsrfToken = (await tokenResponse.json()).requestToken;
        const accountResponse = await fetch('/api/account/me', { credentials: 'same-origin' });
        if (accountResponse.status === 401) {
            applyCurrentAccount(null);
            await Promise.all([lmsLoadCourses(), lmsLoadResources()]);
            if (!lmsControlsReady) { lmsSetupControls(); lmsControlsReady = true; }
            return;
        }
        if (!accountResponse.ok) throw new Error(`Account lookup failed (${accountResponse.status}).`);
        const account = await accountResponse.json();
        applyCurrentAccount(account);
        await lmsLoadPreferences();
        await Promise.all([lmsLoadDashboard(), lmsLoadCourses(), lmsLoadResources(), loadGrievanceTable(), lmsLoadAdmin(), lmsLoadCompliance(), lmsLoadProfile()]);
        if (!lmsControlsReady) { lmsSetupControls(); lmsControlsReady = true; }
    } catch (error) {
        console.error('Sadachar could not load the account workspace.', error);
        if (error.message === 'Please sign in to use this feature.') applyCurrentAccount(null);
        else if (AccessEdState.currentUser) markHomeLearningUnavailable();
        const live = document.getElementById('screen-announcer');
        if (live) live.textContent = error.message;
    }
}

async function lmsLoadDashboard() {
    if (!AccessEdState.currentUser) return;
    const role = AccessEdState.currentUser.role;
    if (role === 'Parent') {
        const parentData = await lmsJson('/api/learning/parent-home');
        await renderParentHome(parentData);
        return;
    }
    if (role === 'Teacher') {
        const teacherData = await lmsJson('/api/learning/teacher-home');
        await renderTeacherHome(teacherData);
        return;
    }
    if (role !== 'Student') return;
    const data = await lmsJson('/api/learning/dashboard');
    await renderHomePersonalization(data);
    const stats = data.stats;
    for (const [id, value] of Object.entries({ 'stat-enrolled': stats.enrolledCourses, 'stat-resources': stats.accessibleResources,
        'stat-streak': `${stats.readingStreak} days`, 'stat-tickets': stats.openSupportTickets,
        'stat-completed': stats.completedCourses, 'stat-in-progress': stats.inProgressCourses,
        'stat-hours': stats.learningHours, 'stat-progress': `${stats.overallProgress}%`,
        'stat-viewed-resources': stats.viewedResources, 'stat-bookmarked-resources': stats.bookmarkedResources,
        'stat-completed-resources': stats.completedResources })) {
        const element = document.getElementById(id); if (element) element.textContent = value;
    }
    const pending = document.getElementById('stat-pending'); if (pending) pending.textContent = stats.pendingAssignments;
    const assessmentCount = document.getElementById('stat-assessments'); if (assessmentCount) assessmentCount.textContent = stats.upcomingAssessments;
    const weekly = document.getElementById('weekly-activity');
    if (weekly) {
        const activityByDate = new Map(data.weeklyActivity.map(item => [item.date.slice(0, 10), item]));
        const days = Array.from({ length: 7 }, (_, index) => { const day = new Date(); day.setHours(0, 0, 0, 0); day.setDate(day.getDate() - 6 + index); return day; });
        const toLocalDateKey = day => `${day.getFullYear()}-${String(day.getMonth() + 1).padStart(2, '0')}-${String(day.getDate()).padStart(2, '0')}`;
        const entries = days.map(day => activityByDate.get(toLocalDateKey(day)) || { seconds: 0, performanceScore: 0, completedItems: 0, averageQuizScore: null });
        const formatMin = sec => sec <= 0 ? 0 : Math.max(1, Math.round(sec / 60));
        const totalSec = entries.reduce((a, b) => a + (b.seconds || 0), 0);
        const activePerfs = entries.filter(e => (e.performanceScore || 0) > 0);
        const avgPerf = activePerfs.length ? Math.round(activePerfs.reduce((a, b) => a + b.performanceScore, 0) / activePerfs.length) : 0;
        weekly.innerHTML = days.map((day, index) => {
            const entry = entries[index];
            const perf = entry.performanceScore || 0;
            const mins = formatMin(entry.seconds || 0);
            const extra = entry.averageQuizScore != null ? ` · Quiz ${entry.averageQuizScore}%` : '';
            return `<div class="weekly-activity-row"><span>${day.toLocaleDateString([], { weekday: 'short' })}</span><progress max="100" value="${perf}" aria-label="${day.toLocaleDateString()}: ${perf}% performance, ${mins} minutes"></progress><span>${perf}% · ${mins} min${extra}</span></div>`;
        }).join('');
        document.getElementById('weekly-total').textContent = `${avgPerf}% avg performance · ${formatMin(totalSec)} min this week`;
    }
    const recommendations = document.getElementById('learning-recommendations');
    if (recommendations) {
        const weak = data.recommendations.map(item => `<article class="mb-3"><strong>Review ${lmsEscape(item.topic)}</strong><p class="small">Average score: ${Math.round(item.averageScore)}% over ${item.attempts} attempt${item.attempts === 1 ? '' : 's'}.</p>${item.resources.length ? item.resources.map(resource => `<button class="course-secondary d-block mb-1" data-resource-topic="${lmsEscape(item.topic)}">${lmsEscape(resource.title)} · ${lmsEscape(resource.type)}</button>`).join('') : '<p class="small">No related resource is available yet.</p>'}</article>`).join('');
        const strong = data.topicPerformance.filter(topic => topic.averageScore >= 80).map(topic => `<p><strong>Strength:</strong> ${lmsEscape(topic.topic)} · ${Math.round(topic.averageScore)}% across ${topic.attempts} attempt${topic.attempts === 1 ? '' : 's'}</p>`).join('');
        recommendations.innerHTML = weak + strong || '<p class="text-muted">Take a quiz to get recommendations based on your results.</p>';
        recommendations.querySelectorAll('[data-resource-topic]').forEach(button => button.addEventListener('click', () => { navigateToScreen('screen-resources'); const search = document.getElementById('resource-search'); search.value = button.dataset.resourceTopic; lmsPage = 1; lmsLoadResources(); }));
    }
    const profileHistory = document.getElementById('profile-learning-history');
    if (profileHistory) profileHistory.innerHTML = `<p>${stats.enrolledCourses} enrolled courses · ${stats.completedCourses} completed · ${stats.learningHours} learning hours</p><p>Overall lesson completion: ${stats.overallProgress}% · Current learning streak: ${stats.readingStreak} days</p><p>Last activity: ${data.lastActivityUtc ? new Date(data.lastActivityUtc).toLocaleString() : 'No activity recorded'}</p>`;
    const scoreTrend = document.getElementById('quiz-score-trend');
    if (scoreTrend) scoreTrend.innerHTML = data.scoreTrend.length ? data.scoreTrend.map(item => `<div class="d-flex justify-content-between py-1 border-bottom"><span>${lmsEscape(item.topic || 'Assessment')} · ${new Date(item.attemptedAtUtc).toLocaleDateString()}</span><strong>${item.score}%</strong></div>`).join('') : '<p class="small text-muted">No quiz scores recorded yet.</p>';
    const list = document.getElementById('continue-learning-list');
    if (list) {
        list.innerHTML = data.courses.length ? data.courses.map(course => {
            const lessonId = (data.recentLesson?.courseId === course.id && data.recentLesson?.lessonId) || course.resumeLessonId || course.lessons[0]?.id;
            const lessonTitle = course.lessons.find(l => l.id === lessonId)?.title || 'No lessons published yet';
            return `<article class="featured-course"><div class="course-progress" role="img" aria-label="${course.progress} percent complete"><span>${course.progress}%</span></div><div class="featured-course-copy"><h3>${lmsEscape(course.title)}</h3><p>${lmsEscape(lessonTitle)} · ${lmsEscape(course.subject)}</p><div class="course-actions">${lessonId ? `<button class="hero-cta" data-resume-lesson="${lessonId}"><i class="bi bi-play-fill"></i> Resume</button>` : ''}<span>${course.completed} of ${course.lessons.length} lessons complete</span></div></div></article>`;
        }).join('') : '<p class="text-muted">You are not enrolled in a course yet. Browse the course catalog to get started.</p>';
        list.querySelectorAll('[data-resume-lesson]').forEach(button => button.addEventListener('click', () => lmsOpenLesson(button.dataset.resumeLesson)));
    }
    const schedule = document.getElementById('schedule-list');
    if (schedule) schedule.innerHTML = data.schedule.length ? data.schedule.map(event => {
        const start = new Date(event.startsAtUtc);
        return `<div class="schedule-row"><span class="schedule-date">${start.toLocaleDateString([], { weekday: 'short' })}<strong>${start.getDate()}</strong></span><div><strong>${lmsEscape(event.title)}</strong><small>${start.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })} · ${lmsEscape(event.type)}${event.accessNotes ? ` · ${lmsEscape(event.accessNotes)}` : ''}</small></div></div>`;
    }).join('') : '<p class="text-muted">No upcoming classes or deadlines.</p>';
    const assessmentList = document.getElementById('assessment-list');
    if (assessmentList) assessmentList.innerHTML = data.assessments.length ? data.assessments.map(item => `<article class="schedule-row"><div><strong>${lmsEscape(item.title)}</strong><small>Due ${new Date(item.dueAtUtc).toLocaleString()}</small></div>${item.isSubmitted ? '<span class="course-status status-ready">Submitted</span>' : `<button class="course-secondary" data-submit-assignment="${item.id}">Submit</button>`}</article>`).join('') : '<p class="text-muted">No upcoming assignments.</p>';
    assessmentList?.querySelectorAll('[data-submit-assignment]').forEach(button => button.addEventListener('click', async () => {
        const submissionText = prompt('Enter your assignment response'); if (!submissionText?.trim()) return;
        try { await lmsJson(`/api/learning/assignments/${button.dataset.submitAssignment}/submit`, { method: 'POST', body: JSON.stringify(submissionText.trim()) }); await lmsLoadDashboard(); }
        catch (error) { alert(error.message); }
    }));
    const announcements = document.getElementById('announcement-list');
    if (announcements) announcements.innerHTML = data.announcements.length ? data.announcements.map(item => `<article class="announcement-row"><span class="announcement-dot" aria-hidden="true"></span><div><strong>${lmsEscape(item.title)}${item.isRead ? '' : ' (new)'}</strong><p class="small mb-1">${lmsEscape(item.body)}</p><small>${new Date(item.publishedAtUtc).toLocaleString()}</small>${!item.isRead ? `<button class="course-secondary" data-read-announcement="${item.id}">Mark as read</button>` : ''}${AccessEdState.currentUser?.role === 'Admin' ? `<div><button class="course-secondary" data-edit-announcement="${item.id}">Edit</button><button class="course-secondary ms-2" data-delete-announcement="${item.id}">Delete</button></div>` : ''}</div></article>`).join('') : '<p class="text-muted">No announcements yet.</p>';
    announcements?.querySelectorAll('[data-read-announcement]').forEach(button => button.addEventListener('click', async () => {
        await lmsJson(`/api/learning/announcements/${button.dataset.readAnnouncement}/read`, { method: 'POST' }); await lmsLoadDashboard();
    }));
    announcements?.querySelectorAll('[data-edit-announcement]').forEach(button => button.addEventListener('click', async () => {
        const item = data.announcements.find(a => a.id === button.dataset.editAnnouncement); if (!item) return;
        const title = prompt('Announcement title', item.title); if (!title?.trim()) return;
        const body = prompt('Announcement text', item.body); if (body === null) return;
        try { await lmsJson(`/api/learning/admin/announcements/${item.id}`, { method: 'PUT', body: JSON.stringify({ title, body, isPublished: true }) }); await lmsLoadDashboard(); }
        catch (error) { alert(error.message); }
    }));
    announcements?.querySelectorAll('[data-delete-announcement]').forEach(button => button.addEventListener('click', async () => {
        if (!confirm('Delete this announcement?')) return;
        try { await lmsJson(`/api/learning/admin/announcements/${button.dataset.deleteAnnouncement}`, { method: 'DELETE' }); await lmsLoadDashboard(); }
        catch (error) { alert(error.message); }
    }));
    const notificationDot = document.querySelector('.notification-dot');
    if (notificationDot) notificationDot.hidden = !data.announcements.some(item => !item.isRead);
}

async function lmsLoadProfile() {
    if (AccessEdState.currentUser?.role !== 'Student') return;
    const saved = await lmsJson('/api/learning/bookmarks');
    const host = document.getElementById('saved-resources'); if (!host) return;
    const items = [...saved.resources, ...saved.lessons];
    host.innerHTML = items.length ? items.map(item => `<p>${lmsEscape(item.title)} · ${lmsEscape(item.type)}${item.fileUrl ? ` · <a href="${lmsEscape(item.fileUrl)}">Open</a>` : ''}</p>`).join('') : '<p class="text-muted">No saved learning items yet.</p>';
}

function lmsExtractYouTubeId(url) {
    if (typeof url !== 'string' || !url.trim()) return null;
    const match = url.match(/(?:youtube\.com\/(?:watch\?(?:.*&)?v=|embed\/|shorts\/)|youtu\.be\/)([A-Za-z0-9_-]{11})/i);
    return match ? match[1] : null;
}

function lmsGetCuratedYouTubeUrl(subject, title) {
    const key = `${subject || ''} ${title || ''}`.toLowerCase();
    if (key.includes('data structure') || key.includes('algorithm') || key.includes('linked list')) return 'https://www.youtube.com/watch?v=RBSGKlAvoiM';
    if (key.includes('database') || key.includes('sql') || key.includes('normali')) return 'https://www.youtube.com/watch?v=HXV3zeQKqGY';
    if (key.includes('web') || key.includes('html') || key.includes('css') || key.includes('wcag')) return 'https://www.youtube.com/watch?v=e2nkq3h1P68';
    if (key.includes('digital') || key.includes('assistive') || key.includes('screen reader')) return 'https://www.youtube.com/watch?v=3f31oufqFSM';
    if (key.includes('communication') || key.includes('english')) return 'https://www.youtube.com/watch?v=HAnw168huqA';
    if (key.includes('math') || key.includes('ganita')) return 'https://www.youtube.com/watch?v=9G0m3w4y8Yk';
    if (key.includes('science') || key.includes('curiosity') || key.includes('exploration')) return 'https://www.youtube.com/watch?v=2X4Q9uK6iE0';
    return 'https://www.youtube.com/watch?v=RBSGKlAvoiM';
}

function lmsOpenYouTubePreview(url, title) {
    const ytId = lmsExtractYouTubeId(url);
    const dialog = document.getElementById('resource-preview-dialog');
    const content = document.getElementById('resource-preview-content');
    if (!ytId || !dialog || !content) {
        window.open(url, '_blank', 'noopener,noreferrer');
        return;
    }
    document.getElementById('resource-preview-heading').textContent = title || 'YouTube Video Lecture';
    const descEl = document.getElementById('resource-preview-description');
    if (descEl) descEl.textContent = 'Watch directly here or open on YouTube in a new tab.';
    content.innerHTML = `<iframe class="yt-embed-frame" src="https://www.youtube.com/embed/${ytId}?autoplay=1" title="${lmsEscape(title || 'YouTube lecture')}" allow="accelerometer; autoplay; clipboard-write; encrypted-media; gyroscope; picture-in-picture" allowfullscreen></iframe>`;
    if (typeof dialog.showModal === 'function') {
        activeYouTubeWatchStart = Date.now();
        dialog.dataset.ytTitle = title || 'YouTube Video Lecture';
        dialog.showModal();
    }
    else window.open(url, '_blank', 'noopener,noreferrer');
}

function lmsGetLocalCourseFlags() {
    try { return JSON.parse(localStorage.getItem('sadachar_course_flags') || '{}'); }
    catch { return {}; }
}

function lmsSetLocalCourseFlag(courseId, key, value) {
    const flags = lmsGetLocalCourseFlags();
    flags[courseId] = { ...(flags[courseId] || {}), [key]: value };
    localStorage.setItem('sadachar_course_flags', JSON.stringify(flags));
}

function lmsGetLocalResourceFlags() {
    try { return JSON.parse(localStorage.getItem('sadachar_resource_flags') || '{}'); }
    catch { return {}; }
}

function lmsSetLocalResourceFlag(resourceId, key, value) {
    const flags = lmsGetLocalResourceFlags();
    flags[resourceId] = { ...(flags[resourceId] || {}), [key]: value };
    localStorage.setItem('sadachar_resource_flags', JSON.stringify(flags));
}

function lmsGetCourseVisual(subject, index) {
    const key = (subject || '').toLowerCase();
    const palettes = [
        'linear-gradient(135deg, #dff4ff 0%, #c7e6ff 100%)',
        'linear-gradient(135deg, #e5f7ef 0%, #c8eedc 100%)',
        'linear-gradient(135deg, #f3ecff 0%, #e1d4ff 100%)',
        'linear-gradient(135deg, #fff3e1 0%, #ffe0b5 100%)',
        'linear-gradient(135deg, #ffe8ef 0%, #ffd0df 100%)'
    ];
    let icon = `<svg class="edu-thumb-art" viewBox="0 0 80 80" aria-hidden="true"><rect x="10" y="16" width="60" height="42" rx="8" fill="#4f46e5"/><rect x="16" y="22" width="48" height="26" rx="4" fill="#fff"/><path d="M26 32h28M26 39h18" stroke="#6366f1" stroke-width="3" stroke-linecap="round"/><rect x="28" y="60" width="24" height="5" rx="2.5" fill="#312e81"/></svg>`;
    if (key.includes('data') && key.includes('base')) {
        icon = `<svg class="edu-thumb-art" viewBox="0 0 80 80" aria-hidden="true"><ellipse cx="40" cy="22" rx="22" ry="8" fill="#0d9488"/><path d="M18 22v16c0 4.4 9.8 8 22 8s22-3.6 22-8V22" fill="#14b8a6"/><path d="M18 38v16c0 4.4 9.8 8 22 8s22-3.6 22-8V38" fill="#0f766e"/><ellipse cx="40" cy="22" rx="22" ry="8" fill="#5eead4"/></svg>`;
    } else if (key.includes('comm')) {
        icon = `<svg class="edu-thumb-art" viewBox="0 0 80 80" aria-hidden="true"><rect x="12" y="16" width="42" height="28" rx="9" fill="#eb5e45"/><path d="M22 44v9l10-9" fill="#eb5e45"/><rect x="30" y="34" width="38" height="24" rx="8" fill="#fbbf24"/><circle cx="42" cy="46" r="2.5" fill="#29243f"/><circle cx="49" cy="46" r="2.5" fill="#29243f"/><circle cx="56" cy="46" r="2.5" fill="#29243f"/></svg>`;
    } else if (key.includes('web')) {
        icon = `<svg class="edu-thumb-art" viewBox="0 0 80 80" aria-hidden="true"><rect x="10" y="14" width="60" height="48" rx="8" fill="#7c3aed"/><rect x="10" y="14" width="60" height="12" rx="4" fill="#5b21b6"/><circle cx="18" cy="20" r="2.2" fill="#f87171"/><circle cx="25" cy="20" r="2.2" fill="#fbbf24"/><circle cx="32" cy="20" r="2.2" fill="#34d399"/><path d="M27 36l-7 7 7 7M53 36l7 7-7 7M43 34l-6 18" stroke="#fff" stroke-width="3.2" stroke-linecap="round" stroke-linejoin="round" fill="none"/></svg>`;
    } else if (key.includes('digital')) {
        icon = `<svg class="edu-thumb-art" viewBox="0 0 80 80" aria-hidden="true"><circle cx="40" cy="40" r="24" fill="#2563eb"/><path d="M24 40h32M40 16c7 7 7 41 0 48M40 16c-7 7-7 41 0 48" stroke="#bfdbfe" stroke-width="2.5" fill="none"/></svg>`;
    }
    return { bg: palettes[index % palettes.length], icon };
}

async function lmsLoadCourses() {
    const role = AccessEdState.currentUser?.role || 'Guest';
    const query = new URLSearchParams();
    if (role === 'Guest') query.set('publicOnly', 'true');
    const search = document.getElementById('course-search')?.value.trim();
    const subject = document.getElementById('course-subject')?.value.trim();
    const enrollment = document.getElementById('course-enrollment')?.value;
    if (search) query.set('q', search);
    if (subject) query.set('subject', subject);
    if (enrollment && role === 'Student' && ['enrolled', 'available'].includes(enrollment)) query.set('enrollment', enrollment);
    const allCourses = await lmsJson(`/api/learning/courses?${query}`);
    const localFlags = lmsGetLocalCourseFlags();

    // Populate Left Sidebar Category list (only when not narrowed by subject so counts stay visible)
    const categoryHost = document.getElementById('course-category-sidebar');
    if (categoryHost && (!subject || categoryHost.dataset.populated !== 'true')) {
        const allForCounts = subject ? await lmsJson('/api/learning/courses' + (role === 'Guest' ? '?publicOnly=true' : '')) : allCourses;
        const subjectMap = new Map();
        for (const c of allForCounts) {
            const subj = c.subject || 'General';
            subjectMap.set(subj, (subjectMap.get(subj) || 0) + 1);
        }
        categoryHost.innerHTML = `
            <div class="edu-filter-option ${!subject ? 'is-selected' : ''}" data-subject-filter="">
                <label><input type="radio" name="edu-subject" value="" ${!subject ? 'checked' : ''}> All Subjects</label>
                <span class="edu-filter-count">(${allForCounts.length})</span>
            </div>` +
            [...subjectMap.entries()].sort((a, b) => a[0].localeCompare(b[0])).map(([subj, count]) => `
            <div class="edu-filter-option ${subject === subj ? 'is-selected' : ''}" data-subject-filter="${lmsEscape(subj)}">
                <label><input type="radio" name="edu-subject" value="${lmsEscape(subj)}" ${subject === subj ? 'checked' : ''}> ${lmsEscape(subj)}</label>
                <span class="edu-filter-count">(${count})</span>
            </div>`).join('');
        categoryHost.dataset.populated = 'true';
        categoryHost.querySelectorAll('input[name="edu-subject"]').forEach(radio => {
            radio.addEventListener('change', () => {
                const input = document.getElementById('course-subject');
                if (input) input.value = radio.value;
                categoryHost.querySelectorAll('.edu-filter-option').forEach(opt => opt.classList.toggle('is-selected', opt.dataset.subjectFilter === radio.value));
                lmsLoadCourses();
            });
        });
    }

    // Apply read / saved client filters and sorting
    let courses = allCourses.map(c => {
        const local = localFlags[c.id] || {};
        return {
            ...c,
            isMarkedRead: Boolean(c.isMarkedRead || local.read),
            isBookmarked: Boolean(c.isBookmarked || local.saved)
        };
    });

    if (enrollment === 'read') courses = courses.filter(c => c.isMarkedRead);
    else if (enrollment === 'saved') courses = courses.filter(c => c.isBookmarked);

    const sortMode = document.getElementById('course-sort')?.value || 'title';
    if (sortMode === 'lessons') courses.sort((a, b) => (b.lessons?.length || 0) - (a.lessons?.length || 0));
    else if (sortMode === 'enrolled') courses.sort((a, b) => Number(b.isEnrolled) - Number(a.isEnrolled) || a.title.localeCompare(b.title));
    else courses.sort((a, b) => a.title.localeCompare(b.title));

    const host = document.getElementById('available-courses-list');
    if (!host) return;
    const enrollmentFilter = document.getElementById('course-enrollment-filter-wrap');
    if (enrollmentFilter) enrollmentFilter.hidden = role === 'Admin' || role === 'Teacher' ? false : false;
    const resultCount = document.getElementById('course-results-count');
    if (resultCount) resultCount.innerHTML = `We found <span>${courses.length}</span> course${courses.length === 1 ? '' : 's'} for you`;

    host.innerHTML = courses.length ? courses.map((course, idx) => {
        const visual = lmsGetCourseVisual(course.subject, idx);
        const courseYouTube = course.lessons?.find(l => lmsExtractYouTubeId(l.videoUrl))?.videoUrl || lmsGetCuratedYouTubeUrl(course.subject, course.title);
        const canOpenLessons = (role === 'Student' && course.isEnrolled) || ['Admin', 'Teacher'].includes(role);
        const lessonItemsHtml = course.lessons.length
            ? course.lessons.map(lesson => {
                const lessonVideo = lesson.videoUrl || lmsGetCuratedYouTubeUrl(course.subject, lesson.title);
                const isYt = Boolean(lmsExtractYouTubeId(lessonVideo));
                return `<div class="edu-course-lesson-item">
                    <span>${lmsEscape(lesson.title)}${lesson.durationMinutes ? ` <small class="text-muted">(${lesson.durationMinutes} min)</small>` : ''}</span>
                    <span class="d-inline-flex gap-1">
                        ${canOpenLessons ? `<button type="button" class="edu-action-btn" style="min-height:1.75rem;padding:0.15rem 0.5rem;" data-open-lesson="${lesson.id}">Open</button>` : ''}
                        <a class="edu-action-btn is-youtube" style="min-height:1.75rem;padding:0.15rem 0.5rem;" href="${lmsEscape(lessonVideo)}" target="_blank" rel="noopener noreferrer"><i class="bi bi-youtube" aria-hidden="true"></i> ${isYt ? 'YouTube' : 'Video'}</a>
                    </span>
                </div>`;
            }).join('')
            : '<p class="small text-muted mb-0">No lessons published yet — watch the curated YouTube lecture below.</p>';

        const primaryAction = canOpenLessons && course.lessons.length
            ? `<button type="button" class="edu-action-btn is-primary" data-open-lesson="${course.lessons[0].id}">Open Course <i class="bi bi-arrow-right" aria-hidden="true"></i></button>`
            : role === 'Student' && !course.isEnrolled
                ? `<button type="button" class="edu-action-btn is-primary" data-enroll-course="${course.id}">Enroll &amp; Open <i class="bi bi-arrow-right" aria-hidden="true"></i></button>`
                : role === 'Guest'
                    ? `<a class="edu-action-btn is-primary" href="/Account/Login">Sign in to Enroll <i class="bi bi-arrow-right" aria-hidden="true"></i></a>`
                    : `<button type="button" class="edu-action-btn is-primary" data-watch-course-yt="${lmsEscape(courseYouTube)}" data-watch-title="${lmsEscape(course.title)}">Watch Lecture <i class="bi bi-play-fill" aria-hidden="true"></i></button>`;

        return `<article class="edu-course-card" data-course-id="${course.id}">
            <div class="edu-course-thumb" style="background: ${visual.bg};">
                <span class="edu-thumb-badge">${course.isEnrolled && role === 'Student' ? '✓ Enrolled' : lmsEscape(course.subject || 'Course')}</span>
                ${visual.icon}
                <a class="edu-thumb-youtube-pill" href="${lmsEscape(courseYouTube)}" target="_blank" rel="noopener noreferrer" aria-label="Watch YouTube lecture for ${lmsEscape(course.title)}">
                    <i class="bi bi-youtube" aria-hidden="true"></i> YouTube
                </a>
            </div>
            <div class="edu-course-body">
                <div class="edu-course-meta">
                    <span class="edu-lessons-tag"><i class="bi bi-play-circle text-primary" aria-hidden="true"></i> ${course.lessons.length}x Lesson${course.lessons.length === 1 ? '' : 's'}</span>
                    <span class="edu-subject-pill">${lmsEscape(course.subject || 'General')}</span>
                    <span class="edu-subject-pill">${lmsEscape(course.targetClass || 'All Classes')}</span>
                </div>
                <h3 class="edu-course-title">${lmsEscape(course.title)}</h3>
                <p class="edu-course-desc">${lmsEscape(course.description || 'Open this course to start learning with accessible lessons and videos.')}</p>
                <div class="edu-course-author-row">
                    <span class="edu-course-author"><span class="edu-author-dot" aria-hidden="true">SF</span> Sadachar Faculty</span>
                    <span class="small text-muted fw-semibold">${course.isMarkedRead ? '<span class="text-success">✓ Read</span>' : 'WCAG 2.2 AA'}</span>
                </div>
                <details class="edu-course-lessons-box">
                    <summary>Lessons &amp; YouTube Links (${course.lessons.length})</summary>
                    <div class="mt-2">${lessonItemsHtml}</div>
                </details>
                ${['Admin', 'Teacher'].includes(role) ? `<div class="d-flex gap-2 mt-1"><button class="edu-action-btn" data-edit-course="${course.id}">Edit</button>${role === 'Admin' ? `<button class="edu-action-btn" data-delete-course="${course.id}">Delete</button>` : ''}</div>` : ''}
                <div class="edu-course-actions-footer">
                    <button type="button" class="edu-action-btn ${course.isMarkedRead ? 'is-active-read' : ''}" data-course-mark-read="${course.id}" aria-pressed="${course.isMarkedRead}">
                        <i class="bi ${course.isMarkedRead ? 'bi-check-circle-fill' : 'bi-check2-circle'}" aria-hidden="true"></i> ${course.isMarkedRead ? 'Marked as Read' : 'Mark as Read'}
                    </button>
                    <button type="button" class="edu-action-btn ${course.isBookmarked ? 'is-active-save' : ''}" data-course-bookmark="${course.id}" aria-pressed="${course.isBookmarked}">
                        <i class="bi ${course.isBookmarked ? 'bi-bookmark-fill' : 'bi-bookmark'}" aria-hidden="true"></i> ${course.isBookmarked ? 'Saved' : 'Save'}
                    </button>
                    <button type="button" class="edu-action-btn is-youtube" data-watch-course-yt="${lmsEscape(courseYouTube)}" data-watch-title="${lmsEscape(course.title)}" title="Watch YouTube Lecture">
                        <i class="bi bi-youtube" aria-hidden="true"></i> Video
                    </button>
                    ${primaryAction}
                </div>
            </div>
        </article>`;
    }).join('') : '<p class="text-muted">No published courses match these filters.</p>';

    host.querySelectorAll('[data-open-lesson]').forEach(button => button.addEventListener('click', () => lmsOpenLesson(button.dataset.openLesson)));
    host.querySelectorAll('[data-watch-course-yt]').forEach(button => button.addEventListener('click', () => lmsOpenYouTubePreview(button.dataset.watchCourseYt, button.dataset.watchTitle)));
    host.querySelectorAll('[data-course-mark-read]').forEach(button => button.addEventListener('click', async () => {
        const courseId = button.dataset.courseMarkRead;
        if (role === 'Student') {
            try { await lmsJson(`/api/learning/courses/${courseId}/mark-read`, { method: 'POST' }); await lmsLoadCourses(); }
            catch (error) { alert(error.message); }
        } else {
            const current = button.getAttribute('aria-pressed') === 'true';
            lmsSetLocalCourseFlag(courseId, 'read', !current);
            await lmsLoadCourses();
        }
    }));
    host.querySelectorAll('[data-course-bookmark]').forEach(button => button.addEventListener('click', async () => {
        const courseId = button.dataset.courseBookmark;
        if (role === 'Student') {
            try { await lmsJson(`/api/learning/courses/${courseId}/bookmark`, { method: 'POST' }); await lmsLoadCourses(); }
            catch (error) { alert(error.message); }
        } else {
            const current = button.getAttribute('aria-pressed') === 'true';
            lmsSetLocalCourseFlag(courseId, 'saved', !current);
            await lmsLoadCourses();
        }
    }));
    host.querySelectorAll('[data-enroll-course]').forEach(button => button.addEventListener('click', async () => {
        try { await lmsJson(`/api/learning/courses/${button.dataset.enrollCourse}/enroll`, { method: 'POST' }); await Promise.all([lmsLoadCourses(), lmsLoadDashboard()]); }
        catch (error) { alert(error.message); }
    }));
    host.querySelectorAll('[data-edit-course]').forEach(button => button.addEventListener('click', async () => {
        const course = courses.find(c => c.id === button.dataset.editCourse); if (!course) return;
        const title = prompt('Course title', course.title); if (!title?.trim()) return;
        const subject = prompt('Course subject', course.subject); if (!subject?.trim()) return;
        const description = prompt('Course description', course.description) ?? course.description;
        try { await lmsJson(`/api/learning/admin/courses/${course.id}`, { method: 'PUT', body: JSON.stringify({ title, subject, description, isPublished: course.isPublished }) }); await lmsLoadCourses(); }
        catch (error) { alert(error.message); }
    }));
    host.querySelectorAll('[data-delete-course]').forEach(button => button.addEventListener('click', async () => {
        if (!confirm('Delete this course and its lessons and enrollments?')) return;
        try { await lmsJson(`/api/learning/admin/courses/${button.dataset.deleteCourse}`, { method: 'DELETE' }); await lmsLoadCourses(); await lmsLoadDashboard(); }
        catch (error) { alert(error.message); }
    }));
    for (const course of courses.filter(c => c.isEnrolled)) {
        const quizzes = await lmsJson(`/api/learning/courses/${course.id}/quizzes`);
        const courseBody = host.querySelector('article[data-course-id="' + course.id + '"] .edu-course-body');
        if (courseBody && quizzes.length) {
            const quizList = document.createElement('div'); quizList.className = 'd-flex flex-wrap gap-1 mt-1';
            for (const quiz of quizzes) {
                const button = document.createElement('button'); button.className = 'edu-action-btn'; button.textContent = `${quiz.title} (${quiz.attempts} attempts)`;
                button.addEventListener('click', () => lmsStartQuiz(quiz.id)); quizList.append(button);
            }
            courseBody.insertBefore(quizList, courseBody.querySelector('.edu-course-actions-footer'));
        }
    }
    if (['Admin', 'Teacher'].includes(role)) {
        for (const course of courses) {
            const cardBody = host.querySelector('article[data-course-id="' + course.id + '"] .edu-course-body');
            if (!cardBody || !course.lessons.length) continue;
            const editor = document.createElement('div'); editor.className = 'd-flex flex-wrap gap-1 mt-1';
            for (const lesson of course.lessons) {
                const edit = document.createElement('button'); edit.className = 'edu-action-btn'; edit.textContent = `Edit: ${lesson.title}`; edit.addEventListener('click', async () => {
                    try {
                        const current = await lmsJson(`/api/learning/lessons/${lesson.id}`);
                        const title = prompt('Lesson title', current.title); if (!title?.trim()) return;
                        const content = prompt('Lesson text', current.content); if (content === null) return;
                        const videoUrl = prompt('Video / YouTube URL (optional)', current.videoUrl || '');
                        await lmsJson(`/api/learning/admin/lessons/${lesson.id}`, { method: 'PUT', body: JSON.stringify({ title, content, order: current.order, durationMinutes: current.durationMinutes, videoUrl: videoUrl?.trim() || null, transcriptUrl: current.transcriptUrl }) }); await lmsLoadCourses();
                    } catch (error) { alert(error.message); }
                }); editor.append(edit);
                if (role === 'Admin') {
                    const remove = document.createElement('button'); remove.className = 'edu-action-btn'; remove.textContent = `Del: ${lesson.title}`; remove.addEventListener('click', async () => {
                        if (!confirm(`Delete ${lesson.title}?`)) return;
                        try { await lmsJson(`/api/learning/admin/lessons/${lesson.id}`, { method: 'DELETE' }); await lmsLoadCourses(); }
                        catch (error) { alert(error.message); }
                    }); editor.append(remove);
                }
            }
            cardBody.insertBefore(editor, cardBody.querySelector('.edu-course-actions-footer'));
        }
    }
    const adminPanel = document.getElementById('admin-content-panel');
    if (adminPanel) adminPanel.hidden = !['Admin', 'Teacher'].includes(role);
    ['lesson-course', 'quiz-course', 'assignment-course'].forEach(id => { const select = document.getElementById(id); if (select) select.innerHTML = courses.map(course => `<option value="${course.id}">${lmsEscape(course.title)}</option>`).join(''); });
    const announcementForm = document.getElementById('admin-announcement-form'); if (announcementForm) announcementForm.hidden = role !== 'Admin';
    const scheduleForm = document.getElementById('admin-schedule-form'); if (scheduleForm) scheduleForm.hidden = !['Admin', 'Teacher'].includes(role);
    const assignmentForm = document.getElementById('admin-assignment-form'); if (assignmentForm) assignmentForm.hidden = !['Admin', 'Teacher'].includes(role);
    const lessonForm = document.getElementById('admin-lesson-form'); if (lessonForm) lessonForm.hidden = !['Admin', 'Teacher'].includes(role);
    const quizForm = document.getElementById('admin-quiz-form'); if (quizForm) quizForm.hidden = !['Admin', 'Teacher'].includes(role);
    const teacherList = document.getElementById('teacher-course-list'); if (teacherList) teacherList.innerHTML = courses.map(c => `<p>${lmsEscape(c.title)} · ${c.lessons.length} lessons</p>`).join('') || '<p>No published courses yet.</p>';
    const resourceCourse = document.getElementById('resource-course');
    if (resourceCourse) { const selected = resourceCourse.value; resourceCourse.innerHTML = '<option value="">All courses</option>' + courses.map(c => `<option value="${c.id}">${lmsEscape(c.title)}</option>`).join(''); resourceCourse.value = selected; }
}

async function lmsLoadAdmin() {
    if (!AccessEdState.currentUser || AccessEdState.currentUser.role !== 'Admin') return;
    try {
        const overview = await lmsJson('/api/learning/admin/overview');
        for (const [id, key] of Object.entries({ 'admin-users-count': 'users', 'admin-students-count': 'students', 'admin-courses-count': 'courses', 'admin-resources-count': 'publishedResources', 'admin-enrollments-count': 'enrollments', 'admin-assignments-count': 'pendingAssignments', 'admin-tickets-count': 'openTickets' })) document.getElementById(id).textContent = overview[key];
        const users = await lmsJson('/api/learning/admin/users'); const host = document.getElementById('admin-users-list');
        host.innerHTML = users.map(user => `<tr><td>${lmsEscape(user.fullName)}</td><td>${lmsEscape(user.email)}</td><td>${lmsEscape(user.role)}</td><td>${user.enrolledCourses}</td><td>${user.isActive ? 'Active' : 'Inactive'} <button class="course-secondary" data-user-id="${user.id}" data-active="${!user.isActive}">${user.isActive ? 'Deactivate' : 'Activate'}</button></td></tr>`).join('') || '<tr><td colspan="5">No accounts yet.</td></tr>';
        host.querySelectorAll('[data-user-id]').forEach(button => button.addEventListener('click', async () => { await lmsJson(`/api/learning/admin/users/${encodeURIComponent(button.dataset.userId)}/active`, { method: 'PUT', body: JSON.stringify(button.dataset.active === 'true') }); await lmsLoadAdmin(); }));
        const populateAccountOptions = (selectId, role) => {
            const select = document.getElementById(selectId);
            if (!select) return;
            const previous = select.value;
            const eligible = users.filter(user => user.isActive && user.role === role);
            select.innerHTML = `<option value="">Select ${role.toLowerCase()}</option>` + eligible.map(user => `<option value="${lmsEscape(user.id)}">${lmsEscape(user.fullName)} · ${lmsEscape(user.email)}</option>`).join('');
            if (eligible.some(user => user.id === previous)) select.value = previous;
        };
        populateAccountOptions('admin-parent-account', 'Parent');
        populateAccountOptions('admin-parent-student', 'Student');
        populateAccountOptions('admin-teacher-account', 'Teacher');
        populateAccountOptions('admin-teacher-student', 'Student');
        const parentLinkForm = document.getElementById('admin-parent-link-form');
        if (parentLinkForm) parentLinkForm.onsubmit = async event => {
            event.preventDefault();
            const feedback = document.getElementById('admin-parent-link-feedback');
            try {
                await lmsJson('/api/learning/admin/parent-students', { method: 'POST', body: JSON.stringify({ parentUserId: document.getElementById('admin-parent-account').value, studentUserId: document.getElementById('admin-parent-student').value }) });
                feedback.textContent = 'Parent and student linked.';
                parentLinkForm.reset();
            } catch (error) { feedback.textContent = error.message; }
        };
        const teacherLinkForm = document.getElementById('admin-teacher-link-form');
        if (teacherLinkForm) teacherLinkForm.onsubmit = async event => {
            event.preventDefault();
            const feedback = document.getElementById('admin-teacher-link-feedback');
            try {
                await lmsJson('/api/learning/admin/teacher-students', { method: 'POST', body: JSON.stringify({ teacherUserId: document.getElementById('admin-teacher-account').value, studentUserId: document.getElementById('admin-teacher-student').value }) });
                feedback.textContent = 'Teacher assignment saved.';
                teacherLinkForm.reset();
            } catch (error) { feedback.textContent = error.message; }
        };
        const analytics = await lmsJson('/api/learning/admin/analytics');
        const scoreList = document.getElementById('admin-score-history'); scoreList.innerHTML = analytics.scores.length ? analytics.scores.map(s => `<p>${lmsEscape(s.student)} · ${lmsEscape(s.title)} (${lmsEscape(s.topic)}): ${s.score}% · ${new Date(s.attemptedAtUtc).toLocaleString()}</p>`).join('') : '<p>No quiz attempts have been recorded.</p>';
        document.getElementById('admin-course-enrollments').innerHTML = analytics.enrollments.length ? analytics.enrollments.map(c => `<p>${lmsEscape(c.title)} · ${c.total} enrollment${c.total === 1 ? '' : 's'}</p>`).join('') : '<p>No courses have been created.</p>';
    } catch (error) { const node = document.getElementById('admin-overview-error'); if (node) node.textContent = error.message; }
}

async function lmsLoadCompliance() {
    if (!AccessEdState.currentUser || !['Admin', 'Teacher', 'Admin'].includes(AccessEdState.currentUser.role)) return;
    const response = await lmsFetch('/api/compliance/all'); const body = document.getElementById('compliance-history'); if (!body) return;
    if (!response.ok) { body.innerHTML = '<tr><td colspan="4">Audit history is unavailable for this account.</td></tr>'; return; }
    const logs = await response.json();
    body.innerHTML = logs.length ? logs.map(log => `<tr><td>${lmsEscape(log.materialTitle)}</td><td>${log.wcagScore}%</td><td>${lmsEscape(log.complianceStatusSummary)}</td><td>${new Date(log.auditedAt).toLocaleString()}</td></tr>`).join('') : '<tr><td colspan="4">No audits have been recorded.</td></tr>';
}

async function lmsStartQuiz(id) {
    const quiz = await lmsJson(`/api/learning/quizzes/${id}`);
    const panel = document.getElementById('quiz-panel'); const form = document.getElementById('quiz-form');
    panel.hidden = false; document.getElementById('quiz-heading').textContent = quiz.title;
    form.innerHTML = quiz.questions.map((question, questionIndex) => `<fieldset class="mb-3"><legend>${questionIndex + 1}. ${lmsEscape(question.question)}</legend>${question.options.map((option, optionIndex) => `<label class="d-block"><input type="radio" name="answer-${questionIndex}" value="${optionIndex}" required> ${lmsEscape(option)}</label>`).join('')}</fieldset>`).join('') + '<button class="btn-accessed-primary">Submit quiz</button>';
    form.onsubmit = async event => {
        event.preventDefault();
        const answers = quiz.questions.map((_, index) => Number(new FormData(form).get(`answer-${index}`)));
        try { const result = await lmsJson(`/api/learning/quizzes/${id}/attempts`, { method: 'POST', body: JSON.stringify({ answers }) }); document.getElementById('quiz-feedback').textContent = `Score: ${result.score}%`; await lmsLoadDashboard(); }
        catch (error) { document.getElementById('quiz-feedback').textContent = error.message; }
    };
    panel.scrollIntoView({ behavior: 'smooth', block: 'start' });
}

function lmsSafeResourceUrl(value) {
    if (typeof value !== 'string' || !value.trim()) return null;
    try {
        const url = new URL(value, window.location.origin);
        if (url.protocol === 'https:') return url.href;
        if (url.origin === window.location.origin && url.pathname.startsWith('/uploads/resources/') && !decodeURIComponent(url.pathname).includes('..')) {
            return `${url.pathname}${url.search}${url.hash}`;
        }
    } catch (error) {
        console.error('A resource URL could not be validated.', error);
    }
    return null;
}

function lmsIsUploadedResourceUrl(value) {
    const safeUrl = lmsSafeResourceUrl(value);
    if (!safeUrl || !safeUrl.startsWith('/')) return false;
    return new URL(safeUrl, window.location.origin).pathname.startsWith('/uploads/resources/');
}

function lmsIsPdfResource(safeUrl) {
    if (!safeUrl) return false;
    try {
        return new URL(safeUrl, window.location.origin).pathname.toLowerCase().endsWith('.pdf');
    } catch (error) {
        console.error('A resource file type could not be determined.', error);
        return false;
    }
}

function lmsFormatResourceDate(value) {
    const date = new Date(value);
    return Number.isNaN(date.getTime()) ? 'Date unavailable' : new Intl.DateTimeFormat(undefined, { year: 'numeric', month: 'short', day: 'numeric' }).format(date);
}

function lmsTrackResourceActivity(resourceId, type) {
    if (AccessEdState.currentUser?.role !== 'Student') return;
    const progressSeconds = type === 'resource-viewed' ? 60 : 30;
    lmsJson('/api/learning/activities', {
        method: 'POST',
        body: JSON.stringify({ resourceId, type, progressSeconds, isCompleted: false })
    }).then(() => lmsLoadDashboard().catch(() => {}))
      .catch(error => console.error(`Resource ${type} activity could not be recorded.`, error));
}

async function lmsLoadResources() {
    const role = AccessEdState.currentUser?.role || 'Guest';
    const query = new URLSearchParams({ page: String(lmsPage), pageSize: '12', sort: document.getElementById('resource-sort')?.value || 'recent' });
    if (role === 'Guest') query.set('publicOnly', 'true');
    const title = document.getElementById('resource-search')?.value.trim();
    const subject = document.getElementById('resource-subject')?.value;
    const category = document.getElementById('resource-category')?.value;
    if (title) query.set('title', title);
    if (subject) query.set('subject', subject);
    if (category) query.set('category', category);

    const host = document.getElementById('resource-list');
    const status = document.getElementById('resource-status');
    let page;
    try {
        page = await lmsJson(`/api/learning/resources?${query}`);
    } catch (error) {
        console.error('The study resource library could not be loaded.', error);
        if (host) {
            host.innerHTML = `<div class="resource-error-state" role="alert"><h3>Resources are temporarily unavailable</h3><p>${lmsEscape(error.message)}</p><button class="resource-action" type="button" data-resource-retry>Try again</button></div>`;
            host.querySelector('[data-resource-retry]')?.addEventListener('click', () => lmsLoadResources());
        }
        if (status) status.textContent = 'Study resources could not be loaded.';
        return;
    }

    const recommendationHost = document.getElementById('resource-recommendations');
    if (recommendationHost && role === 'Student') {
        try {
            const recommendations = await lmsJson('/api/learning/resources/recommendations');
            recommendationHost.innerHTML = recommendations.length ? recommendations.map(item => `<article class="col-md-4"><div class="accessed-card h-100"><span class="status-chip audio-badge">${lmsEscape(item.category || item.type)}</span><h4 class="h6 fw-bold mt-2">${lmsEscape(item.title)}</h4><p class="small mb-2">${lmsEscape(item.subject)} · ${item.estimatedMinutes} min</p><button class="resource-action" type="button" data-resource-recommendation="${lmsEscape(item.title)}">Find in library</button></div></article>`).join('') : '<p class="text-muted">Save or open a few resources to receive personalized recommendations.</p>';
            recommendationHost.querySelectorAll('[data-resource-recommendation]').forEach(button => button.addEventListener('click', () => {
                document.getElementById('resource-search').value = button.dataset.resourceRecommendation;
                document.getElementById('resource-category').value = '';
                document.getElementById('resource-subject').value = '';
                lmsPage = 1;
                lmsLoadResources();
                document.getElementById('resource-search').focus();
            }));
        } catch (error) {
            console.error('Learning resource recommendations could not be loaded.', error);
            recommendationHost.innerHTML = '<p class="text-muted">Recommendations are temporarily unavailable.</p>';
        }
    }

    lmsPageCount = Math.max(1, Math.ceil(page.total / page.pageSize));
    const filters = page.filters || {};
    for (const [id, label, values] of [
        ['resource-category', 'All categories', filters.categories || []],
        ['resource-subject', 'All subjects', filters.subjects || []]
    ]) {
        const select = document.getElementById(id);
        if (!select) continue;
        const selected = select.value;
        select.innerHTML = `<option value="">${label}</option>` + values.map(value => `<option value="${lmsEscape(value)}">${lmsEscape(value)}</option>`).join('');
        if (values.includes(selected)) select.value = selected;
    }
    const publishCategory = document.getElementById('new-resource-category-choice');
    if (publishCategory) {
        const selected = publishCategory.value;
        const categories = filters.categories || [];
        publishCategory.innerHTML = '<option value="">Choose a category</option>' + categories.map(value => `<option value="${lmsEscape(value)}">${lmsEscape(value)}</option>`).join('');
        if (categories.includes(selected)) publishCategory.value = selected;
    }

    if (!host) return;
    const totalAvailable = Number(page.totalAvailable ?? page.total);
    const resultCount = document.getElementById('resource-results-count');
    if (resultCount) resultCount.textContent = page.total === totalAvailable ? `${page.total} resource${page.total === 1 ? '' : 's'}` : `${page.total} of ${totalAvailable} resources`;

    if (page.items.length) {
        const localResourceFlags = lmsGetLocalResourceFlags();
        host.innerHTML = page.items.map(resource => {
            const safeUrl = lmsSafeResourceUrl(resource.fileUrl);
            const safeTranscript = lmsSafeResourceUrl(resource.transcriptUrl);
            const safeThumbnail = lmsSafeResourceUrl(resource.thumbnailUrl);
            const primaryYtId = lmsExtractYouTubeId(safeUrl);
            const linkedYtUrl = primaryYtId ? safeUrl : (lmsExtractYouTubeId(safeTranscript) ? safeTranscript : lmsGetCuratedYouTubeUrl(resource.subject, resource.title));
            const isPdf = lmsIsPdfResource(safeUrl);
            const canDownload = safeUrl && lmsIsUploadedResourceUrl(safeUrl);
            const categoryName = resource.category || 'Study Materials';
            const createdAt = lmsEscape(resource.createdAtUtc || '');
            const localRes = localResourceFlags[resource.id] || {};
            const isCompleted = Boolean(resource.isCompleted || localRes.read);
            const isBookmarked = Boolean(resource.isBookmarked || localRes.saved);

            const progress = role === 'Student' && Number(resource.progressPercent) > 0
                ? `<div class="resource-card-status"><span>Progress</span><strong>${Number(resource.progressPercent)}%</strong></div><div class="resource-card-progress" role="progressbar" aria-label="${lmsEscape(resource.title)} progress" aria-valuenow="${Number(resource.progressPercent)}" aria-valuemin="0" aria-valuemax="100"><span style="width:${Number(resource.progressPercent)}%"></span></div>`
                : '';

            const thumbHtml = primaryYtId
                ? `<a class="resource-yt-thumb-wrap" href="${lmsEscape(safeUrl)}" target="_blank" rel="noopener noreferrer" data-watch-yt-modal="${lmsEscape(safeUrl)}" data-watch-yt-title="${lmsEscape(resource.title)}" aria-label="Watch YouTube video: ${lmsEscape(resource.title)}">
                       <img src="https://img.youtube.com/vi/${primaryYtId}/hqdefault.jpg" alt="" loading="lazy">
                       <span class="resource-yt-play-badge"><i class="bi bi-youtube" aria-hidden="true"></i> Play YouTube</span>
                   </a>`
                : (safeThumbnail ? `<img class="resource-card-thumbnail" src="${lmsEscape(safeThumbnail)}" alt="" loading="lazy">` : '');

            const actions = primaryYtId
                ? `<button class="resource-action resource-action-primary" type="button" data-watch-yt-modal="${lmsEscape(safeUrl)}" data-watch-yt-title="${lmsEscape(resource.title)}"><i class="bi bi-play-circle" aria-hidden="true"></i> Watch Video</button>
                   <a class="resource-action edu-action-btn is-youtube" href="${lmsEscape(safeUrl)}" target="_blank" rel="noopener noreferrer" ${role === 'Student' ? `data-resource-open="${resource.id}"` : ''}><i class="bi bi-youtube" aria-hidden="true"></i> YouTube ↗</a>`
                : safeUrl
                    ? `${isPdf ? `<button class="resource-action" type="button" data-resource-preview="${resource.id}"><i class="bi bi-eye" aria-hidden="true"></i> View PDF</button>` : ''}<a class="resource-action resource-action-primary" href="${lmsEscape(safeUrl)}" target="_blank" rel="noopener noreferrer" ${role === 'Student' ? `data-resource-open="${resource.id}"` : ''}><i class="bi bi-box-arrow-up-right" aria-hidden="true"></i> Open</a>${canDownload ? `<a class="resource-action" href="${lmsEscape(safeUrl)}" download="${lmsEscape(resource.fileName || resource.title)}" ${role === 'Student' ? `data-resource-download="${resource.id}"` : ''}><i class="bi bi-download" aria-hidden="true"></i> Download</a>` : ''}<button class="resource-action edu-action-btn is-youtube" type="button" data-watch-yt-modal="${lmsEscape(linkedYtUrl)}" data-watch-yt-title="${lmsEscape(resource.title)} — YouTube Lecture"><i class="bi bi-youtube" aria-hidden="true"></i> Watch YouTube</button><a class="resource-action edu-action-btn is-youtube" href="${lmsEscape(linkedYtUrl)}" target="_blank" rel="noopener noreferrer" aria-label="Open YouTube video for ${lmsEscape(resource.title)}"><i class="bi bi-box-arrow-up-right" aria-hidden="true"></i> YouTube Link</a>`
                    : `<button class="resource-action edu-action-btn is-youtube" type="button" data-watch-yt-modal="${lmsEscape(linkedYtUrl)}" data-watch-yt-title="${lmsEscape(resource.title)}"><i class="bi bi-youtube" aria-hidden="true"></i> Watch YouTube</button><a class="resource-action edu-action-btn is-youtube" href="${lmsEscape(linkedYtUrl)}" target="_blank" rel="noopener noreferrer">YouTube Link</a>`;

            return `<article class="resource-card">
                ${thumbHtml}
                <div class="resource-card-topline"><span class="resource-category-badge">${lmsEscape(categoryName)}</span>${resource.type ? `<span class="resource-type-badge">${lmsEscape(resource.type)}</span>` : ''}</div>
                <h3>${lmsEscape(resource.title)}</h3>
                <p class="resource-card-description">${lmsEscape(resource.description || 'No description provided.')}</p>
                <div class="resource-card-meta"><span><i class="bi bi-book" aria-hidden="true"></i>${lmsEscape(resource.subject || 'General')}</span><time datetime="${createdAt}"><i class="bi bi-calendar3" aria-hidden="true"></i>Added ${lmsEscape(lmsFormatResourceDate(resource.createdAtUtc))}</time></div>
                ${resource.accessibilityNotes ? `<p class="resource-card-description"><strong>Access notes:</strong> ${lmsEscape(resource.accessibilityNotes)}</p>` : ''}
                ${progress}
                <div class="resource-card-actions">${actions}${safeTranscript && !lmsExtractYouTubeId(safeTranscript) ? `<a class="resource-action" href="${lmsEscape(safeTranscript)}" target="_blank" rel="noopener noreferrer">Transcript</a>` : ''}</div>
                ${resource.isPublished ? `<div class="resource-card-actions"><button class="edu-action-btn ${isCompleted ? 'is-active-read' : ''}" type="button" data-resource-complete="${resource.id}" aria-pressed="${isCompleted}"><i class="bi ${isCompleted ? 'bi-check-circle-fill' : 'bi-check2-circle'}" aria-hidden="true"></i> ${isCompleted ? 'Marked as Read' : 'Mark as Read'}</button><button class="edu-action-btn ${isBookmarked ? 'is-active-save' : ''}" type="button" data-bookmark-resource="${resource.id}" aria-pressed="${isBookmarked}"><i class="bi ${isBookmarked ? 'bi-bookmark-fill' : 'bi-bookmark'}" aria-hidden="true"></i> ${isBookmarked ? 'Saved' : 'Save'}</button></div>` : ''}
                ${['Admin', 'Teacher'].includes(role) ? `<div class="resource-card-actions"><button class="course-secondary" type="button" data-edit-resource="${resource.id}">Edit</button><button class="course-secondary" type="button" data-delete-resource="${resource.id}">Delete</button></div>` : ''}
            </article>`;
        }).join('');
        if (status) status.textContent = `Showing ${page.items.length} resources. ${page.total} match the selected filters.`;
    } else if (totalAvailable === 0) {
        host.innerHTML = '<div class="resource-empty-state"><i class="bi bi-journal-bookmark" aria-hidden="true"></i><h3>No published resources yet</h3><p>Accessible study materials will appear here after an teacher or administrator publishes them.</p></div>';
        if (status) status.textContent = 'No published study resources are available yet.';
    } else {
        host.innerHTML = '<div class="resource-empty-state"><i class="bi bi-search" aria-hidden="true"></i><h3>No resources match these filters</h3><p>Try a different title, category, or subject.</p><button class="resource-action" type="button" data-resource-clear-empty>Clear filters</button></div>';
        host.querySelector('[data-resource-clear-empty]')?.addEventListener('click', () => document.getElementById('clear-resource-filters')?.click());
        if (status) status.textContent = 'No resources match the selected filters.';
    }

    host.querySelectorAll('[data-watch-yt-modal]').forEach(el => el.addEventListener('click', event => {
        event.preventDefault();
        lmsOpenYouTubePreview(el.dataset.watchYtModal, el.dataset.watchYtTitle);
    }));
    host.querySelectorAll('[data-resource-preview]').forEach(button => button.addEventListener('click', () => {
        const resource = page.items.find(item => item.id === button.dataset.resourcePreview);
        const resourceUrl = lmsSafeResourceUrl(resource?.fileUrl);
        const dialog = document.getElementById('resource-preview-dialog');
        const content = document.getElementById('resource-preview-content');
        if (!resource || !resourceUrl || !dialog || !content) return;
        document.getElementById('resource-preview-heading').textContent = resource.title;
        content.innerHTML = `<iframe src="${lmsEscape(resourceUrl)}" title="PDF preview: ${lmsEscape(resource.title)}"></iframe>`;
        if (typeof dialog.showModal === 'function') {
            dialog.showModal();
            lmsTrackResourceActivity(resource.id, 'resource-viewed');
        } else {
            window.open(resourceUrl, '_blank', 'noopener,noreferrer');
        }
    }));
    host.querySelectorAll('[data-resource-open]').forEach(link => link.addEventListener('click', () => lmsTrackResourceActivity(link.dataset.resourceOpen, 'resource-opened')));
    host.querySelectorAll('[data-resource-download]').forEach(link => link.addEventListener('click', () => lmsTrackResourceActivity(link.dataset.resourceDownload, 'resource-downloaded')));
    host.querySelectorAll('[data-bookmark-resource]').forEach(button => button.addEventListener('click', async () => {
        const resId = button.dataset.bookmarkResource;
        if (role === 'Student') {
            try { await lmsJson(`/api/learning/resources/${resId}/bookmark`, { method: 'POST' }); await lmsLoadResources(); }
            catch (error) { alert(error.message); }
        } else {
            const current = button.getAttribute('aria-pressed') === 'true';
            lmsSetLocalResourceFlag(resId, 'saved', !current);
            await lmsLoadResources();
        }
    }));
    host.querySelectorAll('[data-resource-complete]').forEach(button => button.addEventListener('click', async () => {
        const resId = button.dataset.resourceComplete;
        if (role === 'Student') {
            const markingComplete = button.getAttribute('aria-pressed') !== 'true';
            try {
                await lmsJson(`/api/learning/activities`, { method: 'POST', body: JSON.stringify({ resourceId: resId, type: 'resource-completed', progressSeconds: markingComplete ? 180 : 0, progressPercent: markingComplete ? 100 : 0, isCompleted: markingComplete }) });
                await lmsLoadResources();
                await lmsLoadDashboard();
            }
            catch (error) { alert(error.message); }
        } else {
            const current = button.getAttribute('aria-pressed') === 'true';
            lmsSetLocalResourceFlag(resId, 'read', !current);
            await lmsLoadResources();
        }
    }));
    host.querySelectorAll('[data-edit-resource]').forEach(button => button.addEventListener('click', async () => {
        const resource = page.items.find(item => item.id === button.dataset.editResource); if (!resource) return;
        const title = prompt('Resource title', resource.title); if (!title?.trim()) return;
        const isPublished = confirm('Publish this resource? Choose Cancel to keep it as a draft.');
        try { await lmsJson(`/api/learning/admin/resources/${resource.id}`, { method: 'PUT', body: JSON.stringify({ title, description: resource.description, type: resource.type, category: resource.category, subject: resource.subject, fileUrl: resource.fileUrl, fileName: resource.fileName, transcriptUrl: resource.transcriptUrl, thumbnailUrl: resource.thumbnailUrl, accessibilityNotes: resource.accessibilityNotes, difficulty: resource.difficulty || 'Beginner', estimatedMinutes: resource.estimatedMinutes || 15, courseId: resource.courseId, isPublished }) }); await lmsLoadResources(); }
        catch (error) { alert(error.message); }
    }));
    host.querySelectorAll('[data-delete-resource]').forEach(button => button.addEventListener('click', async () => {
        if (!confirm('Delete this resource?')) return;
        try { await lmsJson(`/api/learning/admin/resources/${button.dataset.deleteResource}`, { method: 'DELETE' }); await lmsLoadResources(); }
        catch (error) { alert(error.message); }
    }));

    const label = document.getElementById('resource-page-label');
    if (label) label.textContent = `Page ${lmsPage} of ${lmsPageCount} · ${page.total} resources`;
    const previous = document.getElementById('resources-previous');
    const next = document.getElementById('resources-next');
    if (previous) previous.disabled = lmsPage <= 1;
    if (next) next.disabled = lmsPage >= lmsPageCount;
}

async function lmsOpenLesson(id) {
    try {
        const lesson = await lmsJson(`/api/learning/lessons/${id}`);
        activeLesson = lesson;
        document.getElementById('quiz-panel').hidden = true;
        document.getElementById('quiz-form').replaceChildren();
        document.getElementById('quiz-feedback').textContent = '';
        document.getElementById('lesson-breadcrumb').textContent = lesson.courseTitle;
        document.getElementById('screen5-heading').textContent = lesson.title;
        document.getElementById('lesson-content').textContent = lesson.content || '';
        document.getElementById('lesson-duration').textContent = lesson.durationMinutes ? `${lesson.durationMinutes} min lesson` : 'Lesson';
        const completionStatus = document.getElementById('lesson-completion-status');
        completionStatus.textContent = lesson.isCompleted ? 'Completed' : 'In progress';
        completionStatus.classList.toggle('is-complete', lesson.isCompleted);
        const progressLabel = document.getElementById('lesson-progress-label');
        const progressBar = document.getElementById('lesson-progress-bar');
        progressLabel.textContent = `${lesson.courseProgress}%`;
        progressBar.setAttribute('aria-valuenow', String(lesson.courseProgress));
        progressBar.querySelector('span').style.width = `${lesson.courseProgress}%`;
        document.getElementById('lesson-progress-count').textContent = `${lesson.completedLessons} of ${lesson.totalLessons} lessons complete`;
        document.getElementById('lesson-outline-total').textContent = `${lesson.totalLessons} lessons`;
        const outline = document.getElementById('lesson-outline-list');
        outline.innerHTML = lesson.lessons.map((item, index) => `<li><button type="button" data-outline-lesson="${item.id}" ${item.id === lesson.id ? 'aria-current="step"' : ''}><span class="learning-outline-index">${item.isCompleted ? '✓' : index + 1}</span><span class="learning-outline-title">${lmsEscape(item.title)}</span><span class="learning-outline-check">${item.isCompleted ? 'Done' : ''}</span></button></li>`).join('');
        outline.querySelectorAll('[data-outline-lesson]').forEach(button => button.addEventListener('click', () => lmsOpenLesson(button.dataset.outlineLesson)));
        const objectivesPanel = document.getElementById('lesson-objectives-panel');
        const objectives = (lesson.learningObjectives || '').split(/\r?\n/).map(item => item.replace(/^\s*(?:[-*•]|\d+[.)])\s*/, '').trim()).filter(Boolean);
        document.getElementById('lesson-objectives').innerHTML = objectives.map(item => `<li>${lmsEscape(item)}</li>`).join('');
        objectivesPanel.hidden = objectives.length === 0;
        const resources = lesson.resources || [];
        const resourcesPanel = document.getElementById('lesson-resources-panel');
        document.getElementById('lesson-resources').innerHTML = resources.map(resource => {
            const url = lmsSafeResourceUrl(resource.fileUrl);
            return `<article class="learning-resource-item"><div><strong>${lmsEscape(resource.title)}</strong><small>${lmsEscape(resource.description || resource.type || 'Course resource')}</small></div>${url ? `<a href="${lmsEscape(url)}" ${resource.fileName ? `download="${lmsEscape(resource.fileName)}"` : 'target="_blank" rel="noopener noreferrer"'}>${resource.type?.toLowerCase().includes('pdf') || resource.fileName?.toLowerCase().endsWith('.pdf') ? 'Open PDF' : 'Download'}</a>` : '<span class="text-muted small">No file attached</span>'}</article>`;
        }).join('');
        resourcesPanel.hidden = resources.length === 0;
        const quizzes = lesson.quizzes || [];
        const quizzesPanel = document.getElementById('lesson-quizzes-panel');
        const quizList = document.getElementById('lesson-quizzes');
        quizList.replaceChildren();
        quizzes.forEach(quiz => {
            const item = document.createElement('article'); item.className = 'learning-quiz-item';
            const detail = document.createElement('div'); detail.innerHTML = `<strong>${lmsEscape(quiz.title)}</strong><small>${lmsEscape(quiz.topic)} · ${quiz.attempts} attempt${quiz.attempts === 1 ? '' : 's'}</small>`;
            const button = document.createElement('button'); button.type = 'button'; button.className = 'btn-accessed-secondary'; button.textContent = 'Start quiz';
            button.addEventListener('click', () => lmsStartQuiz(quiz.id)); item.append(detail, button); quizList.append(item);
        });
        quizzesPanel.hidden = quizzes.length === 0;
        const media = document.getElementById('lesson-media');
        media.replaceChildren();
        activeVideo = null;
        const safeVideoUrl = lmsSafeResourceUrl(lesson.videoUrl);
        const youtubeId = lmsExtractYouTubeId(safeVideoUrl);
        const isDirectVideo = safeVideoUrl && /\.(mp4|webm|ogg)(?:$|\?)/i.test(safeVideoUrl);
        if (youtubeId) {
            const iframe = document.createElement('iframe');
            iframe.src = `https://www.youtube.com/embed/${youtubeId}`;
            iframe.title = `YouTube lesson video: ${lesson.title}`;
            iframe.className = 'w-100';
            iframe.style.height = 'min(56vh, 460px)';
            iframe.style.border = '0';
            iframe.allow = 'accelerometer; autoplay; clipboard-write; encrypted-media; gyroscope; picture-in-picture';
            iframe.allowFullscreen = true;
            media.append(iframe);
            const ytLink = document.createElement('a');
            ytLink.href = safeVideoUrl;
            ytLink.target = '_blank';
            ytLink.rel = 'noopener noreferrer';
            ytLink.textContent = 'Watch on YouTube ↗';
            media.append(ytLink);
        } else if (isDirectVideo) {
            const video = document.createElement('video'); video.controls = true; video.preload = 'metadata'; video.className = 'w-100'; video.src = safeVideoUrl; video.setAttribute('aria-label', `Lesson video: ${lesson.title}`);
            if (lesson.transcriptUrl && /\.vtt(?:$|\?)/i.test(lesson.transcriptUrl)) { const track = document.createElement('track'); track.kind = 'captions'; track.label = 'English captions'; track.srclang = 'en'; track.src = lmsSafeResourceUrl(lesson.transcriptUrl); video.append(track); }
            activeVideo = video;
            video.addEventListener('loadedmetadata', () => { if (lesson.mediaPositionSeconds > 0 && lesson.mediaPositionSeconds < video.duration) video.currentTime = lesson.mediaPositionSeconds; });
            let lastSave = 0;
            video.addEventListener('timeupdate', () => { if (video.currentTime - lastSave >= 5) { lastSave = video.currentTime; lmsJson('/api/learning/activities', { method: 'POST', body: JSON.stringify({ lessonId: lesson.id, type: 'video', progressSeconds: 0, mediaPositionSeconds: Math.floor(video.currentTime), progressPercent: video.duration ? Math.round(video.currentTime / video.duration * 100) : 0, isCompleted: false }) }).catch(console.error); } });
            video.addEventListener('play', startLearningTimer);
            video.addEventListener('pause', stopLearningTimer);
            video.addEventListener('ended', () => { stopLearningTimer(); lmsJson('/api/learning/activities', { method: 'POST', body: JSON.stringify({ lessonId: lesson.id, type: 'video', mediaPositionSeconds: Math.floor(video.currentTime), progressPercent: 100, progressSeconds: 0, isCompleted: false }) }).catch(console.error); });
            media.append(video);
        } else if (safeVideoUrl) { const link = document.createElement('a'); link.href = safeVideoUrl; link.target = '_blank'; link.rel = 'noopener'; link.textContent = 'Open lesson video'; media.append(link); }
        if (lesson.transcriptUrl) { const transcriptUrl = lmsSafeResourceUrl(lesson.transcriptUrl); if (transcriptUrl) { const link = document.createElement('a'); link.href = transcriptUrl; link.className = 'learning-transcript-link'; link.target = '_blank'; link.rel = 'noopener'; link.textContent = /\.vtt(?:$|\?)/i.test(transcriptUrl) ? 'Download captions' : 'Open transcript'; media.append(link); } }
        const done = document.getElementById('lesson-complete'); done.disabled = lesson.isCompleted; done.textContent = lesson.isCompleted ? 'Lesson completed' : 'Mark as complete';
        const bookmarkButton = document.getElementById('lesson-bookmark'); bookmarkButton.disabled = false; bookmarkButton.textContent = lesson.isBookmarked ? 'Remove bookmark' : 'Bookmark lesson';
        const previous = document.getElementById('lesson-previous'); previous.disabled = !lesson.previousLessonId; previous.onclick = () => lesson.previousLessonId && lmsOpenLesson(lesson.previousLessonId);
        const next = document.getElementById('lesson-next'); next.disabled = !lesson.nextLessonId; next.onclick = () => lesson.nextLessonId && lmsOpenLesson(lesson.nextLessonId);
        if (!isDirectVideo) requestAnimationFrame(() => { const content = document.getElementById('lesson-content'); content.scrollTop = Math.round((content.scrollHeight - content.clientHeight) * lesson.progressPercent / 100); });
        stopLearningTimer();
        if (!isDirectVideo) startLearningTimer();
        document.getElementById('lesson-content').onscroll = null;
        let lastScrollSave = 0;
        document.getElementById('lesson-content').onscroll = event => {
            if (Date.now() - lastScrollSave < 5000) return; lastScrollSave = Date.now();
            const node = event.currentTarget; const percent = Math.round(100 * node.scrollTop / Math.max(1, node.scrollHeight - node.clientHeight));
            lmsJson('/api/learning/activities', { method: 'POST', body: JSON.stringify({ lessonId: lesson.id, type: 'reading', progressSeconds: 0, progressPercent: percent, isCompleted: false }) }).catch(console.error);
        };
        await lmsJson('/api/learning/activities', { method: 'POST', body: JSON.stringify({ lessonId: lesson.id, type: 'lesson-opened', progressSeconds: 0, isCompleted: false }) });
        navigateToScreen('screen-course-details');
        window.SadacharReader?.setElement(document.getElementById('screen-course-details'), `lesson: ${lesson.title}`);
    } catch (error) { alert(error.message); }
}

function lmsSetupControls() {
    document.getElementById('notification-button')?.addEventListener('click', () => {
        if (!AccessEdState.currentUser) { window.location.assign('/Account/Login'); return; }
        window.location.assign('/Notifications');
    });
    const reloadResources = () => { lmsPage = 1; lmsLoadResources(); };
    const reloadCourses = () => lmsLoadCourses().catch(error => {
        const host = document.getElementById('available-courses-list');
        if (host) host.innerHTML = `<p class="text-muted">${lmsEscape(error.message)}</p>`;
    });
    const debounced = callback => { let timer; return () => { clearTimeout(timer); timer = setTimeout(callback, 250); }; };
    ['course-search', 'course-subject'].forEach(id => document.getElementById(id)?.addEventListener('input', debounced(reloadCourses)));
    document.getElementById('edu-sidebar-search-form')?.addEventListener('submit', event => { event.preventDefault(); reloadCourses(); });
    document.getElementById('course-enrollment')?.addEventListener('change', reloadCourses);
    document.getElementById('course-sort')?.addEventListener('change', reloadCourses);
    document.getElementById('clear-course-filters')?.addEventListener('click', () => {
        const s = document.getElementById('course-search'); if (s) s.value = '';
        const sub = document.getElementById('course-subject'); if (sub) sub.value = '';
        const enr = document.getElementById('course-enrollment'); if (enr) enr.value = '';
        const sort = document.getElementById('course-sort'); if (sort) sort.value = 'title';
        document.querySelectorAll('#course-category-sidebar input[name="edu-subject"]').forEach(r => { r.checked = r.value === ''; });
        document.querySelectorAll('#course-category-sidebar .edu-filter-option').forEach(opt => opt.classList.toggle('is-selected', opt.dataset.subjectFilter === ''));
        reloadCourses();
    });
    const gridBtn = document.getElementById('courses-view-grid');
    const listBtn = document.getElementById('courses-view-list');
    const coursesHost = document.getElementById('available-courses-list');
    gridBtn?.addEventListener('click', () => {
        coursesHost?.classList.remove('is-list-view');
        gridBtn.classList.add('active'); gridBtn.setAttribute('aria-pressed', 'true');
        listBtn?.classList.remove('active'); listBtn?.setAttribute('aria-pressed', 'false');
    });
    listBtn?.addEventListener('click', () => {
        coursesHost?.classList.add('is-list-view');
        listBtn.classList.add('active'); listBtn.setAttribute('aria-pressed', 'true');
        gridBtn?.classList.remove('active'); gridBtn?.setAttribute('aria-pressed', 'false');
    });
    ['resource-subject', 'resource-category', 'resource-sort'].forEach(id => document.getElementById(id)?.addEventListener('change', reloadResources));
    document.getElementById('resource-search')?.addEventListener('input', debounced(reloadResources));
    document.getElementById('resource-filters')?.addEventListener('submit', event => { event.preventDefault(); reloadResources(); });
    document.getElementById('clear-resource-filters')?.addEventListener('click', () => {
        document.getElementById('resource-search').value = '';
        document.getElementById('resource-category').value = '';
        document.getElementById('resource-subject').value = '';
        document.getElementById('resource-sort').value = 'recent';
        reloadResources();
    });
    const resourcePreviewDialog = document.getElementById('resource-preview-dialog');
    document.getElementById('resource-preview-close')?.addEventListener('click', () => resourcePreviewDialog?.close());
    resourcePreviewDialog?.addEventListener('keydown', event => {
        if (event.key === 'Escape') {
            event.preventDefault();
            resourcePreviewDialog.close();
        }
    });
    resourcePreviewDialog?.addEventListener('close', () => {
        document.getElementById('resource-preview-content').replaceChildren();
        if (activeYouTubeWatchStart && AccessEdState.currentUser?.role === 'Student') {
            const watchedSeconds = Math.max(15, Math.round((Date.now() - activeYouTubeWatchStart) / 1000));
            const ytTopic = resourcePreviewDialog.dataset.ytTitle || 'YouTube Video Lecture';
            activeYouTubeWatchStart = null;
            lmsJson('/api/learning/activities', {
                method: 'POST',
                body: JSON.stringify({ type: 'video', progressSeconds: Math.min(86400, watchedSeconds), topic: ytTopic, isCompleted: false })
            }).then(() => lmsLoadDashboard().catch(() => {})).catch(() => {});
        } else {
            activeYouTubeWatchStart = null;
        }
    });
    document.getElementById('resources-previous')?.addEventListener('click', () => { if (lmsPage > 1) { lmsPage--; lmsLoadResources(); } });
    document.getElementById('resources-next')?.addEventListener('click', () => { if (lmsPage < lmsPageCount) { lmsPage++; lmsLoadResources(); } });
    document.addEventListener('visibilitychange', () => {
        if (!activeLesson) return;
        if (document.hidden) stopLearningTimer(true); else startLearningTimer();
    });
    window.addEventListener('pagehide', () => stopLearningTimer(true));
    document.getElementById('lesson-complete')?.addEventListener('click', async event => {
        if (!activeLesson || activeLesson.isCompleted) return;
        const button = event.currentTarget; button.disabled = true;
        try {
            const progress = await lmsJson(`/api/learning/lessons/${activeLesson.id}/complete`, { method: 'POST' });
            activeLesson.isCompleted = true; activeLesson.courseProgress = progress.courseProgress;
            stopLearningTimer();
            document.getElementById('lesson-completion-status').textContent = 'Completed';
            document.getElementById('lesson-completion-status').classList.add('is-complete');
            button.textContent = 'Lesson completed';
            document.getElementById('lesson-progress-label').textContent = `${progress.courseProgress}%`;
            const bar = document.getElementById('lesson-progress-bar'); bar.setAttribute('aria-valuenow', String(progress.courseProgress)); bar.querySelector('span').style.width = `${progress.courseProgress}%`;
            document.getElementById('lesson-progress-count').textContent = `${progress.completedLessons} of ${progress.totalLessons} lessons complete`;
            const current = document.querySelector(`#lesson-outline-list [data-outline-lesson="${activeLesson.id}"]`);
            if (current) { current.querySelector('.learning-outline-index').textContent = '✓'; current.querySelector('.learning-outline-check').textContent = 'Done'; }
            await lmsLoadDashboard();
        } catch (error) { button.disabled = false; document.getElementById('lesson-completion-status').textContent = error.message; }
    });
    document.getElementById('lesson-read-aloud')?.addEventListener('click', () => { navigateToScreen('screen-tts-reader'); window.SadacharReader?.play(); });
    document.getElementById('lesson-bookmark')?.addEventListener('click', async () => { if (!activeLesson) return; const result = await lmsJson(`/api/learning/lessons/${activeLesson.id}/bookmark`, { method: 'POST' }); activeLesson.isBookmarked = result.isBookmarked; document.getElementById('lesson-bookmark').textContent = result.isBookmarked ? 'Remove bookmark' : 'Bookmark lesson'; });

    document.querySelectorAll('[data-prof-tab]').forEach(tabBtn => tabBtn.addEventListener('click', () => {
        const target = tabBtn.dataset.profTab;
        document.querySelectorAll('[data-prof-tab]').forEach(btn => {
            btn.setAttribute('aria-selected', String(btn === tabBtn));
        });
        ['personal', 'accessibility', 'security', 'learning'].forEach(panelKey => {
            const panel = document.getElementById(`prof-tab-${panelKey}`);
            if (panel) panel.hidden = panelKey !== target;
        });
    }));

    const syncSpaPrefsControls = async () => {
        if (!AccessEdState.currentUser) return;
        try {
            const prefs = await lmsJson('/api/learning/preferences');
            const fs = document.getElementById('prof-pref-fontsize'); if (fs) fs.value = String(prefs.fontSize || 100);
            const ff = document.getElementById('prof-pref-fontfamily'); if (ff) ff.value = prefs.fontFamily || 'default';
            const th = document.getElementById('prof-pref-theme'); if (th) th.value = window.SadacharTheme?.normalize(prefs.theme) || 'light';
            const ra = document.getElementById('prof-pref-readaloud'); if (ra) ra.checked = prefs.readAloud !== false;
            const lt = document.getElementById('prof-pref-largetargets'); if (lt) lt.checked = Boolean(prefs.largeTargets);
            const en = document.getElementById('prof-pref-emailnotif'); if (en) en.checked = prefs.emailNotifications !== false;
            const lr = document.getElementById('prof-pref-reminders'); if (lr) lr.checked = prefs.learningReminders !== false;
        } catch {}
    };
    syncSpaPrefsControls();

    const photoInput = document.getElementById('prof-photo-input');
    const photoStatus = document.getElementById('profile-photo-status');
    const uploadSelectedPhoto = async file => {
        if (!file) return;
        if (!AccessEdState.currentUser) {
            if (photoStatus) photoStatus.textContent = 'Please sign in to upload a profile photo.';
            return;
        }
        const previewImg = document.getElementById('profile-avatar-img');
        const avatarFallback = document.getElementById('profile-avatar');
        const reader = new FileReader();
        reader.onload = () => {
            if (previewImg && typeof reader.result === 'string') {
                previewImg.src = reader.result;
                previewImg.hidden = false;
                if (avatarFallback) avatarFallback.hidden = true;
            }
        };
        reader.readAsDataURL(file);

        const formData = new FormData();
        formData.append('photo', file);
        if (photoStatus) photoStatus.textContent = 'Uploading photo...';
        try {
            const res = await lmsJson('/api/account/me/photo', { method: 'POST', body: formData });
            const updated = await lmsJson('/api/account/me');
            AccessEdState.currentUser = updated;
            syncAuthenticatedUserUi(updated);
            if (photoStatus) photoStatus.textContent = res?.message || 'Profile photo updated.';
        } catch (error) {
            if (photoStatus) photoStatus.textContent = error.message;
        }
    };

    document.getElementById('prof-photo-trigger')?.addEventListener('click', () => photoInput?.click());
    document.getElementById('prof-photo-upload-btn')?.addEventListener('click', () => photoInput?.click());
    photoInput?.addEventListener('change', () => uploadSelectedPhoto(photoInput.files?.[0]));

    const dropzone = document.getElementById('prof-photo-dropzone');
    dropzone?.addEventListener('dragover', event => { event.preventDefault(); dropzone.classList.add('is-dragover'); });
    dropzone?.addEventListener('dragleave', () => dropzone.classList.remove('is-dragover'));
    dropzone?.addEventListener('drop', event => {
        event.preventDefault();
        dropzone.classList.remove('is-dragover');
        uploadSelectedPhoto(event.dataTransfer?.files?.[0]);
    });

    document.getElementById('prof-photo-remove')?.addEventListener('click', async () => {
        if (!AccessEdState.currentUser) return;
        if (photoStatus) photoStatus.textContent = 'Removing photo...';
        try {
            const res = await lmsJson('/api/account/me/photo', { method: 'DELETE' });
            const updated = await lmsJson('/api/account/me');
            AccessEdState.currentUser = updated;
            syncAuthenticatedUserUi(updated);
            if (photoStatus) photoStatus.textContent = res?.message || 'Profile photo removed.';
        } catch (error) {
            if (photoStatus) photoStatus.textContent = error.message;
        }
    });

    document.getElementById('copy-student-id')?.addEventListener('click', async () => {
        const sid = document.getElementById('profile-student-id')?.textContent;
        if (!sid) return;
        try {
            await navigator.clipboard.writeText(sid);
            if (photoStatus) photoStatus.textContent = `Copied Student ID: ${sid}`;
        } catch {}
    });

    document.getElementById('profile-personal-form')?.addEventListener('submit', async event => {
        event.preventDefault();
        const feedback = document.getElementById('profile-feedback');
        if (!AccessEdState.currentUser) {
            if (feedback) feedback.textContent = 'Please sign in first to update your profile.';
            return;
        }
        const body = {
            fullName: document.getElementById('prof-name').value.trim(),
            email: document.getElementById('prof-email').value.trim(),
            phoneNumber: document.getElementById('prof-phone')?.value.trim() || '',
            disability: Number(document.getElementById('prof-disability')?.value ?? 0)
        };
        if (feedback) feedback.textContent = 'Saving changes...';
        try {
            const updated = await lmsJson('/api/account/me', { method: 'PUT', body: JSON.stringify(body) });
            AccessEdState.currentUser = updated;
            syncAuthenticatedUserUi(updated);
            if (feedback) feedback.textContent = 'Profile changes saved to database.';
        } catch (error) {
            if (feedback) feedback.textContent = error.message;
        }
    });

    document.getElementById('reset-profile')?.addEventListener('click', () => {
        syncAuthenticatedUserUi(AccessEdState.currentUser);
        const feedback = document.getElementById('profile-feedback');
        if (feedback) feedback.textContent = 'Reverted unsaved edits.';
    });

    document.getElementById('save-profile-prefs')?.addEventListener('click', async () => {
        const fb = document.getElementById('profile-prefs-feedback');
        if (!AccessEdState.currentUser) {
            if (fb) fb.textContent = 'Please sign in to save account preferences.';
            return;
        }
        const fontSize = Number(document.getElementById('prof-pref-fontsize')?.value || 100);
        const fontFamily = document.getElementById('prof-pref-fontfamily')?.value || 'default';
        const theme = document.getElementById('prof-pref-theme')?.value || 'light';
        const readAloud = Boolean(document.getElementById('prof-pref-readaloud')?.checked);
        const largeTargets = Boolean(document.getElementById('prof-pref-largetargets')?.checked);
        const emailNotifications = Boolean(document.getElementById('prof-pref-emailnotif')?.checked);
        const learningReminders = Boolean(document.getElementById('prof-pref-reminders')?.checked);

        Object.assign(AccessEdState.accessibility, { fontSize, fontFamily, theme, readAloud, largeTargets });
        applyAccessibilitySettings();

        try {
            await lmsJson('/api/learning/preferences', {
                method: 'PUT',
                body: JSON.stringify({
                    userId: '',
                    fontSize,
                    fontFamily,
                    theme,
                    lineSpacing: AccessEdState.accessibility.lineSpacing || 1.6,
                    reduceMotion: Boolean(AccessEdState.accessibility.reduceMotion),
                    underlineLinks: Boolean(AccessEdState.accessibility.underlineLinks),
                    readAloud,
                    largeTargets,
                    visualAlerts: Boolean(AccessEdState.accessibility.visualAlerts),
                    simpleLanguage: Boolean(AccessEdState.accessibility.simpleLanguage),
                    voiceControl: Boolean(AccessEdState.accessibility.voiceControl),
                    emailNotifications,
                    learningReminders,
                    grievanceUpdates: true
                })
            });
            if (fb) fb.textContent = 'Accessibility preferences saved.';
        } catch (error) {
            if (fb) fb.textContent = error.message;
        }
    });

    document.querySelectorAll('[data-toggle-pw]').forEach(btn => btn.addEventListener('click', () => {
        const input = document.getElementById(btn.dataset.togglePw);
        if (!input) return;
        const show = input.type === 'password';
        input.type = show ? 'text' : 'password';
        btn.innerHTML = show ? '<i class="bi bi-eye-slash"></i>' : '<i class="bi bi-eye"></i>';
    }));

    document.getElementById('prof-new-password')?.addEventListener('input', event => {
        const val = event.currentTarget.value || '';
        const bar = document.getElementById('prof-pw-strength-bar');
        const label = document.getElementById('prof-pw-strength-label');
        let score = 0;
        if (val.length >= 8) score++;
        if (/\d/.test(val)) score++;
        if (/[A-Z]/.test(val) && /[a-z]/.test(val)) score++;
        if (/[^A-Za-z0-9]/.test(val)) score++;
        const widths = ['0%', '28%', '55%', '80%', '100%'];
        const colors = ['transparent', '#dc3545', '#fd7e14', '#0d6efd', '#198754'];
        const texts = ['At least 8 characters including a number', 'Weak — add numbers/letters', 'Fair — good start', 'Strong password', 'Very strong password'];
        if (bar) { bar.style.width = widths[score]; bar.style.backgroundColor = colors[score]; }
        if (label) label.textContent = texts[score];
    });

    document.getElementById('profile-password-form')?.addEventListener('submit', async event => {
        event.preventDefault();
        const fb = document.getElementById('password-feedback');
        if (!AccessEdState.currentUser) {
            if (fb) fb.textContent = 'Please sign in first.';
            return;
        }
        const currentPassword = document.getElementById('prof-current-password').value;
        const newPassword = document.getElementById('prof-new-password').value;
        const confirmPassword = document.getElementById('prof-confirm-password').value;
        if (newPassword !== confirmPassword) {
            if (fb) fb.textContent = 'The new passwords do not match.';
            return;
        }
        if (fb) fb.textContent = 'Updating password...';
        try {
            const res = await lmsJson('/api/account/me/password', {
                method: 'POST',
                body: JSON.stringify({ currentPassword, newPassword, confirmPassword })
            });
            event.currentTarget.reset();
            if (fb) fb.textContent = res?.message || 'Password updated successfully.';
        } catch (error) {
            if (fb) fb.textContent = error.message;
        }
    });
    document.getElementById('admin-course-form')?.addEventListener('submit', async event => {
        event.preventDefault();
        try { await lmsJson('/api/learning/admin/courses', { method: 'POST', body: JSON.stringify({ title: document.getElementById('new-course-title').value, subject: document.getElementById('new-course-subject').value, targetClass: document.getElementById('new-course-class')?.value || 'All Classes', description: document.getElementById('new-course-description').value, isPublished: true }) }); event.target.reset(); await lmsLoadCourses(); document.getElementById('admin-form-feedback').textContent = 'Course published.'; }
        catch (error) { document.getElementById('admin-form-feedback').textContent = error.message; }
    });
    document.getElementById('admin-resource-form')?.addEventListener('submit', async event => {
        event.preventDefault();
        const feedback = document.getElementById('resource-publish-feedback');
        try {
            let uploaded = {};
            const file = document.getElementById('new-resource-file').files[0];
            const externalUrl = document.getElementById('new-resource-url').value.trim();
            const relatedYoutubeUrl = document.getElementById('new-resource-youtube-url')?.value.trim() || null;
            if (!file && !externalUrl) {
                feedback.textContent = 'Upload a file or enter an external learning link.';
                return;
            }
            if (file) { const form = new FormData(); form.append('file', file); uploaded = await lmsJson('/api/learning/admin/resources/upload', { method: 'POST', body: form }); }
            await lmsJson('/api/learning/admin/resources', { method: 'POST', body: JSON.stringify({
                title: document.getElementById('new-resource-title').value,
                description: document.getElementById('new-resource-description').value,
                type: document.getElementById('new-resource-type').value,
                category: document.getElementById('new-resource-category-choice').value,
                subject: document.getElementById('new-resource-subject').value,
                fileUrl: uploaded.url || externalUrl || null,
                fileName: uploaded.fileName || null,
                transcriptUrl: relatedYoutubeUrl,
                courseId: null,
                isPublished: true,
                difficulty: 'Beginner',
                estimatedMinutes: 15
            }) });
            event.target.reset();
            feedback.textContent = 'Resource published and available in the library.';
            await lmsLoadResources();
        } catch (error) { feedback.textContent = error.message; }
    });
    document.getElementById('admin-category-form')?.addEventListener('submit', async event => {
        event.preventDefault(); const feedback = document.getElementById('admin-form-feedback');
        try { await lmsJson('/api/learning/admin/categories', { method: 'POST', body: JSON.stringify({ name: document.getElementById('new-resource-category').value, description: document.getElementById('new-resource-category-description').value, isActive: true }) }); event.target.reset(); feedback.textContent = 'Category added.'; await lmsLoadResources(); }
        catch (error) { feedback.textContent = error.message; }
    });
    document.getElementById('admin-lesson-form')?.addEventListener('submit', async event => {
        event.preventDefault(); const feedback = document.getElementById('admin-form-feedback');
        const videoUrl = document.getElementById('lesson-video-url')?.value.trim() || null;
        try { await lmsJson(`/api/learning/admin/courses/${document.getElementById('lesson-course').value}/lessons`, { method: 'POST', body: JSON.stringify({ title: document.getElementById('lesson-title').value, content: document.getElementById('lesson-text').value, learningObjectives: document.getElementById('lesson-objectives-input').value, order: Number(document.getElementById('lesson-order').value), durationMinutes: 0, videoUrl }) }); event.target.reset(); feedback.textContent = 'Lesson added.'; await lmsLoadCourses(); }
        catch (error) { feedback.textContent = error.message; }
    });
    document.getElementById('admin-quiz-form')?.addEventListener('submit', async event => {
        event.preventDefault(); const options = document.getElementById('quiz-options').value.split('|').map(value => value.trim()).filter(Boolean);
        const correctOption = Number(document.getElementById('quiz-answer').value) - 1;
        const feedback = document.getElementById('admin-form-feedback');
        if (options.length < 2 || correctOption < 0 || correctOption >= options.length) { feedback.textContent = 'Add at least two options and a valid correct option number.'; return; }
        try { await lmsJson('/api/learning/admin/quizzes', { method: 'POST', body: JSON.stringify({ courseId: document.getElementById('quiz-course').value, title: document.getElementById('quiz-topic').value, topic: document.getElementById('quiz-topic').value, isPublished: true, questions: [{ question: document.getElementById('quiz-question').value, options, correctOption }] }) }); event.target.reset(); feedback.textContent = 'Quiz published.'; await lmsLoadCourses(); }
        catch (error) { feedback.textContent = error.message; }
    });
    document.getElementById('admin-announcement-form')?.addEventListener('submit', async event => {
        event.preventDefault(); const feedback = document.getElementById('admin-form-feedback');
        try { await lmsJson('/api/learning/admin/announcements', { method: 'POST', body: JSON.stringify({ title: document.getElementById('announcement-title').value, body: document.getElementById('announcement-body').value, isPublished: true }) }); event.target.reset(); feedback.textContent = 'Announcement published.'; await lmsLoadDashboard(); }
        catch (error) { feedback.textContent = error.message; }
    });
    document.getElementById('admin-assignment-form')?.addEventListener('submit', async event => {
        event.preventDefault(); const feedback = document.getElementById('admin-form-feedback');
        try { await lmsJson('/api/learning/admin/assignments', { method: 'POST', body: JSON.stringify({ courseId: document.getElementById('assignment-course').value, title: document.getElementById('assignment-title').value, dueAtUtc: new Date(document.getElementById('assignment-due').value).toISOString(), description: document.getElementById('assignment-description').value, isPublished: true }) }); event.target.reset(); feedback.textContent = 'Assignment published.'; await lmsLoadDashboard(); }
        catch (error) { feedback.textContent = error.message; }
    });
    document.getElementById('admin-schedule-form')?.addEventListener('submit', async event => {
        event.preventDefault(); const feedback = document.getElementById('admin-form-feedback');
        try { await lmsJson('/api/learning/admin/schedule', { method: 'POST', body: JSON.stringify({ title: document.getElementById('schedule-title').value, type: document.getElementById('schedule-type').value, startsAtUtc: new Date(document.getElementById('schedule-start').value).toISOString(), accessNotes: document.getElementById('schedule-notes').value, userId: null, courseId: null }) }); event.target.reset(); feedback.textContent = 'Schedule event published.'; await lmsLoadDashboard(); }
        catch (error) { feedback.textContent = error.message; }
    });
}

async function lmsLoadPreferences() {
    if (!AccessEdState.currentUser) return;
    const saved = await lmsJson('/api/learning/preferences');
    AccessEdState.accessibility = { ...AccessEdState.accessibility, fontSize: saved.fontSize, fontFamily: saved.fontFamily,
        theme: window.SadacharTheme?.normalize(saved.theme) || 'light', lineSpacing: Number(saved.lineSpacing), reduceMotion: saved.reduceMotion,
        underlineLinks: saved.underlineLinks, readAloud: saved.readAloud, largeTargets: saved.largeTargets,
        visualAlerts: saved.visualAlerts, simpleLanguage: saved.simpleLanguage, voiceControl: saved.voiceControl };
    applyAccessibilitySettings({ savePreference: false });
    const feedback = document.getElementById('accessibility-settings-feedback');
    if (feedback) feedback.textContent = 'Your saved accessibility settings are active.';
}

const lmsOriginalApplyAccessibility = applyAccessibilitySettings;
applyAccessibilitySettings = function (options) {
    lmsOriginalApplyAccessibility(options);
    if (!AccessEdState.currentUser || !lmsCsrfToken || options?.savePreference === false) return;
    clearTimeout(preferenceSaveTimer);
    const feedback = document.getElementById('accessibility-settings-feedback');
    if (feedback) feedback.textContent = 'Saving your accessibility settings…';
    preferenceSaveTimer = setTimeout(async () => {
        try {
            await lmsJson('/api/learning/preferences', { method: 'PUT', body: JSON.stringify({
                fontSize: AccessEdState.accessibility.fontSize, fontFamily: AccessEdState.accessibility.fontFamily,
                theme: AccessEdState.accessibility.theme, lineSpacing: AccessEdState.accessibility.lineSpacing,
                reduceMotion: AccessEdState.accessibility.reduceMotion, underlineLinks: AccessEdState.accessibility.underlineLinks,
                readAloud: AccessEdState.accessibility.readAloud, largeTargets: AccessEdState.accessibility.largeTargets,
                visualAlerts: AccessEdState.accessibility.visualAlerts, simpleLanguage: AccessEdState.accessibility.simpleLanguage,
                voiceControl: AccessEdState.accessibility.voiceControl
            }) });
            if (feedback) feedback.textContent = 'Accessibility settings saved to your account.';
        } catch (error) {
            console.error('Accessibility preferences were not saved.', error);
            if (feedback) feedback.textContent = 'Settings could not be saved. Check your connection and try again.';
        }
    }, 300);
};

loadCurrentAccount = lmsBoot;

window.addEventListener('sadachar:themechange', event => {
    AccessEdState.accessibility.theme = event.detail.theme;
    applyAccessibilitySettings();
});

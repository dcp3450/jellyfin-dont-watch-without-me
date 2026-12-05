(() => {
    'use strict';

    const apiRoot = new URL('./Items/', document.currentScript.src);
    const label = 'Don’t watch without me';
    const list = typeof Intl.ListFormat === 'function'
        ? new Intl.ListFormat('en', { style: 'long', type: 'conjunction' })
        : { format: names => names.join(', ') };
    const style = document.createElement('style');
    style.textContent = `
        .watch-together-button, .watch-together-status { --watch-together-active-color: #45e0d1; }
        .watch-together-button svg { width: 1.5em; height: 1.5em; }
        .watch-together-button svg path { fill: #fff; }
        .watch-together-button[data-active="true"] svg path { fill: var(--watch-together-active-color); }
        .watch-together-button[hidden], .watch-together-status[hidden] { display: none !important; }
        .watch-together-status { color: var(--watch-together-active-color); }
        .watch-together-status { margin-block: .5em; overflow-wrap: anywhere; }
        .watch-together-dialog { background: #202326; color: #fff; border: 0; border-radius: .6em;
            width: min(28em, calc(100vw - 3em)); max-height: 85vh; box-sizing: border-box; padding: 1.25em; }
        .watch-together-dialog::backdrop { background: #000a; }
        .watch-together-dialog h2 { margin-top: 0; }
        .watch-together-options { max-height: 40vh; overflow: auto; }
        .watch-together-options label { display: flex; gap: .75em; align-items: center; padding: .65em .25em; }
        .watch-together-actions { display: flex; flex-wrap: wrap; gap: .5em; margin-top: 1em; }
        .watch-together-actions button { background: #353a40; color: inherit; border: 0; border-radius: .25em;
            min-height: 2.75em; padding: .45em .75em; font: inherit; cursor: pointer; }
        .watch-together-actions button[type="submit"] { background: #006eb5; }
        .watch-together-dialog :focus-visible { outline: 2px solid #45e0d1; outline-offset: 2px; }
        .watch-together-error { color: #ffb4ab; }
        .watch-together-list { width: min(60em, calc(100vw - 2em)); max-height: calc(100dvh - 2em); }
        .watch-together-list-header { display: flex; justify-content: space-between; align-items: center; gap: 1em; }
        .watch-together-list-header h2, .watch-together-list-header .watch-together-actions { margin: 0; }
        .watch-together-list-items { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 16em), 1fr));
            gap: .75em; list-style: none; margin: 0; padding: 0; }
        .watch-together-list-item { display: flex; align-items: center; gap: .75em; min-height: 6em;
            padding: .5em; color: inherit; background: #2d3136; border-radius: .35em; text-decoration: none; }
        .watch-together-list-item:hover { background: #353a40; }
        .watch-together-list-item img { width: 3.5em; height: 5em; object-fit: cover; border-radius: .25em; }
        .watch-together-list-item strong, .watch-together-list-item span { display: block; overflow-wrap: anywhere; }
        .watch-together-list-item span { color: #d0d5da; margin-top: .25em; }
        .watch-together-modern-link { display: flex; align-items: center; gap: 1.5em; padding: .65em 1em;
            color: inherit; text-decoration: none; }
        .watch-together-modern-link:hover, .watch-together-modern-link:focus-visible { background: #ffffff15; }
    `;
    document.head.append(style);

    let current;
    let watchList;
    let pending = false;

    function create(tag, className, content) {
        const element = document.createElement(tag);
        if (className) element.className = className;
        if (content) element.textContent = content;
        return element;
    }

    function sessionMatches(state) {
        return window.ApiClient === state.client
            && state.client.getCurrentUserId() === state.userId
            && window.location.hash === state.route;
    }

    function renderListSection(state, title, items, caption, empty) {
        const section = create('section');
        section.append(create('h3', '', title));
        if (!items.length) {
            section.append(create('p', '', empty));
            return section;
        }

        const cards = create('ul', 'watch-together-list-items');
        for (const item of items) {
            const row = create('li');
            const link = create('a', 'watch-together-list-item');
            const parameters = new URLSearchParams({ id: item.id, serverId: state.client.serverId() });
            link.href = '#/details?' + parameters;
            link.addEventListener('click', () => state.dialog.close());
            if (item.hasImage) {
                const image = create('img');
                image.alt = '';
                image.loading = 'lazy';
                image.addEventListener('error', () => image.remove(), { once: true });
                image.src = state.client.getUrl(`Items/${item.id}/Images/Primary`, { maxHeight: 160 });
                link.append(image);
            }
            const text = create('div');
            text.append(create('strong', '', item.title), create('span', '', caption(item.people)));
            link.append(text);
            row.append(link);
            cards.append(row);
        }
        section.append(cards);
        return section;
    }

    async function loadWatchList(state) {
        if (state.loading) return;
        state.loading = true;
        try {
            const entries = await state.client.ajax({
                type: 'GET', url: new URL('../Requests', apiRoot).href, dataType: 'json'
            });
            if (watchList !== state || !state.dialog.open || !sessionMatches(state)) return;

            state.contents.replaceChildren(
                renderListSection(state, 'Requested for me', entries.incoming,
                    names => 'Requested by ' + list.format(names), 'No one has requested a title with you yet.'),
                renderListSection(state, 'My requests', entries.outgoing,
                    names => names.length ? 'With ' + list.format(names) : 'No selected viewers are currently available.',
                    'No watch requests yet. Use the eye on a title to make one.')
            );
        } catch {
            if (watchList !== state || !state.dialog.open || !sessionMatches(state)) return;
            const retry = create('button', '', 'Try again');
            retry.type = 'button';
            retry.addEventListener('click', () => void loadWatchList(state));
            const actions = create('div', 'watch-together-actions');
            actions.append(retry);
            state.contents.replaceChildren(create('p', 'watch-together-error', 'Could not load watch requests.'), actions);
        } finally {
            state.loading = false;
        }
    }

    function openWatchList(link) {
        const client = window.ApiClient;
        const userId = client?.getCurrentUserId();
        if (watchList?.dialog.open || !userId || !isLocalClient(client)) return;

        const dialog = create('dialog', 'watch-together-dialog watch-together-list');
        dialog.setAttribute('aria-labelledby', 'watch-together-list-heading');
        const heading = create('h2', '', 'Watch Together');
        heading.id = 'watch-together-list-heading';
        const close = create('button', '', 'Close');
        close.type = 'button';
        close.addEventListener('click', () => dialog.close());
        const actions = create('div', 'watch-together-actions');
        actions.append(close);
        const header = create('div', 'watch-together-list-header');
        header.append(heading, actions);
        const contents = create('div');
        const loading = create('p', '', 'Loading watch requests…');
        loading.setAttribute('role', 'status');
        contents.append(loading);
        dialog.append(header, contents);
        document.body.append(dialog);
        const state = { client, userId, route: location.hash, dialog, contents };
        watchList = state;
        dialog.addEventListener('close', () => {
            dialog.remove();
            if (watchList === state) {
                watchList = null;
                if (sessionMatches(state) && link.getClientRects().length) link.focus();
            }
        });
        dialog.showModal();
        void loadWatchList(state);
    }

    function isLocalClient(client) {
        return new URL(client.getUrl('WatchTogether/Items/'), location.href).href === apiRoot.href;
    }

    function syncWatchListNavigation(available) {
        if (!available) {
            document.querySelectorAll('.watch-together-nav').forEach(element => element.remove());
            return;
        }

        const userMenu = document.querySelector('#app-user-menu [role="menu"]');
        if (userMenu && !userMenu.querySelector('.watch-together-nav')) {
            const settings = userMenu.querySelector('a[href$="#/mypreferencesmenu"]') || userMenu.firstElementChild;
            if (settings) {
                const entry = create('li', `${settings.className} watch-together-nav`);
                entry.setAttribute('role', 'menuitem');
                entry.setAttribute('aria-haspopup', 'dialog');
                entry.tabIndex = -1;
                const icon = create('span', 'MuiListItemIcon-root');
                const glyph = create('span', 'material-icons visibility');
                glyph.setAttribute('aria-hidden', 'true');
                icon.append(glyph);
                entry.append(icon, create('span', 'MuiListItemText-root', 'Watch Together'));
                entry.addEventListener('click', () => {
                    const userButton = document.querySelector('[aria-controls="app-user-menu"]');
                    entry.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
                    requestAnimationFrame(() => openWatchList(userButton || entry));
                });
                entry.addEventListener('keydown', event => {
                    if (event.key !== 'Enter' && event.key !== ' ') return;
                    event.preventDefault();
                    entry.click();
                });
                settings.after(entry);
            }
        }

        for (const home of document.querySelectorAll('.mainDrawer a[href$="#/home"], .MuiDrawer-paper a[href$="#/home"]')) {
            const modern = home.closest('.MuiDrawer-paper');
            const anchor = modern ? home.closest('li') : home;
            if (!anchor || anchor.parentElement.querySelector(':scope > .watch-together-nav')) continue;

            const link = create('a', modern ? 'watch-together-modern-link' : 'navMenuOption lnkMediaFolder');
            link.href = '#';
            link.setAttribute('aria-haspopup', 'dialog');
            const icon = create('span', 'material-icons navMenuOptionIcon visibility');
            icon.setAttribute('aria-hidden', 'true');
            link.append(icon, create('span', 'navMenuOptionText', 'Watch Together'));
            link.addEventListener('click', event => {
                event.preventDefault();
                openWatchList(link);
            });
            const entry = modern ? create('li') : link;
            if (modern) entry.append(link);
            entry.classList.add('watch-together-nav');
            anchor.after(entry);
        }
    }

    async function request(state, method = 'GET', body) {
        if (!sessionMatches(state)) throw new Error('Jellyfin session changed');

        return state.client.ajax({
            type: method,
            url: new URL(state.itemId, apiRoot).href,
            dataType: method === 'GET' ? 'json' : undefined,
            contentType: body ? 'application/json' : undefined,
            data: body && JSON.stringify(body)
        });
    }

    function display(state, item) {
        if (current !== state || !sessionMatches(state)) return;
        state.item = item;
        state.button.hidden = false;
        state.button.dataset.active = String(item.requests.length > 0);
        state.status.replaceChildren(...item.requests.map(({ owner, viewers }) =>
            create('div', '', owner + ' wants to watch this' + (viewers.length ? ' with ' + list.format(viewers) : ''))));
        state.status.hidden = item.requests.length === 0;
    }

    async function edit(state) {
        if (state.dialog || state.opening) return;
        state.opening = true;
        try {
            display(state, await request(state));
        } catch {
            if (current === state) {
                state.status.hidden = false;
                state.status.textContent = 'Could not load watch requests. Try again.';
            }
            return;
        } finally {
            state.opening = false;
        }
        if (current !== state || !sessionMatches(state)) return;

        const { eligibleViewers, myViewerIds } = state.item;
        const selected = new Set(myViewerIds || []);
        const dialog = create('dialog', 'watch-together-dialog');
        dialog.setAttribute('aria-label', label);
        const heading = create('h2', '', label);
        const instructions = create('p', '', eligibleViewers.length
            ? 'Choose who you want to watch this with. Saving with no selections removes your request.'
            : 'No viewers are available for this item.');
        const form = create('form');
        const options = create('div', 'watch-together-options');
        const checks = eligibleViewers.map(({ id, name }) => {
            const row = create('label');
            const check = create('input');
            check.type = 'checkbox';
            check.value = id;
            check.checked = selected.has(id);
            row.append(check, document.createTextNode(name));
            options.append(row);
            return check;
        });

        const error = create('p', 'watch-together-error');
        error.setAttribute('role', 'alert');
        error.hidden = true;
        const actions = create('div', 'watch-together-actions');
        const save = create('button', '', 'Save');
        save.type = 'submit';
        const clear = create('button', '', 'Clear');
        const cancel = create('button', '', 'Cancel');
        for (const action of [clear, cancel]) action.type = 'button';
        clear.disabled = checks.length === 0;
        clear.addEventListener('click', () => checks.forEach(check => { check.checked = false; }));
        cancel.addEventListener('click', () => dialog.close());
        actions.append(save, clear, cancel);
        form.append(options, error, actions);
        dialog.append(heading, instructions, form);
        document.body.append(dialog);
        state.dialog = dialog;
        dialog.addEventListener('close', () => {
            dialog.remove();
            state.dialog = null;
            if (current === state && state.button.isConnected) state.button.focus();
        });

        let saving = false;
        async function persist(viewerIds) {
            if (saving) return;
            saving = true;
            const enabled = [save, clear, cancel, ...checks].filter(control => !control.disabled);
            enabled.forEach(control => { control.disabled = true; });
            try {
                await request(state, 'PUT', { viewerIds });
                display(state, await request(state));
                dialog.close();
            } catch {
                error.textContent = 'Could not update your request. Try again.';
                error.hidden = false;
            } finally {
                saving = false;
                enabled.forEach(control => { control.disabled = false; });
            }
        }
        dialog.addEventListener('cancel', event => {
            if (saving) event.preventDefault();
        });
        dialog.addEventListener('keydown', event => {
            const directions = { ArrowUp: -1, ArrowLeft: -1, ArrowDown: 1, ArrowRight: 1 };
            if (!(event.key in directions)) return;
            const controls = [...checks, save, clear, cancel]
                .filter(control => !control.disabled && !control.hidden);
            const index = controls.indexOf(document.activeElement);
            if (index < 0) return;
            event.preventDefault();
            event.stopPropagation();
            controls[(index + directions[event.key] + controls.length) % controls.length].focus();
        });
        form.addEventListener('submit', event => {
            event.preventDefault();
            void persist(checks.filter(check => check.checked).map(check => check.value));
        });
        dialog.showModal();
        (checks[0] || save).focus();
    }

    function sync() {
        const route = window.location.hash;
        const [path, search] = route.replace(/^#\/?/, '').split('?');
        const parameters = new URLSearchParams(search);
        const itemId = parameters.get('id');
        const serverId = parameters.get('serverId');
        const client = window.ApiClient;
        const userId = client?.getCurrentUserId();
        const localSession = Boolean(userId && isLocalClient(client));
        if (watchList && !sessionMatches(watchList)) watchList.dialog.close();
        syncWatchListNavigation(localSession);
        const row = document.querySelector('.itemDetailPage:not(.hide) .mainDetailButtons');
        const play = row?.querySelector('.btnPlay');
        const valid = path === 'details' && /^[a-f0-9-]{32,36}$/i.test(itemId || '')
            && play && localSession && (!serverId || serverId === client.serverId());

        if (current && (!valid || current.row !== row || !sessionMatches(current))) {
            const previous = current;
            current = null;
            previous.dialog?.close();
            previous.button.remove();
            previous.status.remove();
        }
        if (!valid || current) return;

        const button = create('button', 'button-flat detailButton watch-together-button');
        button.type = 'button';
        button.title = label;
        button.setAttribute('aria-label', label);
        button.setAttribute('aria-haspopup', 'dialog');
        button.hidden = true;
        // Google Material Icons, filled Visibility, Apache-2.0.
        button.innerHTML = '<span class="detailButton-content"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M12 4.5C7 4.5 2.73 7.61 1 12c1.73 4.39 6 7.5 11 7.5s9.27-3.11 11-7.5c-1.73-4.39-6-7.5-11-7.5zm0 12.5c-2.76 0-5-2.24-5-5s2.24-5 5-5 5 2.24 5 5-2.24 5-5 5zm0-8c-1.66 0-3 1.34-3 3s1.34 3 3 3 3-1.34 3-3-1.34-3-3-3z"/></svg></span>';
        const status = create('div', 'watch-together-status');
        status.setAttribute('role', 'status');
        status.hidden = true;
        const state = { row, route, client, userId, itemId, button, status };
        current = state;
        button.addEventListener('click', () => void edit(state));
        status.id = 'watch-together-status';
        button.setAttribute('aria-describedby', status.id);
        play.after(button);
        row.after(status);
        void request(state).then(item => display(state, item)).catch(() => {});
    }

    function scheduleSync() {
        if (pending) return;
        pending = true;
        requestAnimationFrame(() => {
            pending = false;
            sync();
        });
    }

    new MutationObserver(scheduleSync).observe(document.body, { childList: true, subtree: true, attributes: true, attributeFilter: ['class'] });
    window.addEventListener('hashchange', scheduleSync);
    window.addEventListener('focus', () => {
        if (watchList?.dialog.open && sessionMatches(watchList)) void loadWatchList(watchList);
        if (current && sessionMatches(current)) {
            const state = current;
            void request(state).then(item => display(state, item)).catch(() => {});
        }
        scheduleSync();
    });
    scheduleSync();
})();

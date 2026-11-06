(() => {
    const menu = document.querySelector('[data-menu]');
    menu?.addEventListener('click', () => {
        const open = document.querySelector('#navigation').classList.toggle('open');
        menu.setAttribute('aria-expanded', String(open));
    });
    document.addEventListener('click', event => {
        if (!event.target.closest('#navigation') && !event.target.closest('[data-menu]')) {
            document.querySelector('#navigation')?.classList.remove('open');
            menu?.setAttribute('aria-expanded', 'false');
        }
    });
    document.addEventListener('keydown', event => {
        if (event.key === 'Escape') {
            document.querySelector('#navigation')?.classList.remove('open');
            menu?.setAttribute('aria-expanded', 'false');
        }
    });
    document.querySelectorAll('[data-refresh]').forEach(button => button.addEventListener('click', () => location.reload()));
    const refresh = document.querySelector('[data-auto-refresh]');
    if (refresh) {
        try { refresh.checked = sessionStorage.getItem('conecta-refresh') === 'true'; } catch { /* armazenamento opcional */ }
        refresh.addEventListener('change', () => {
            try { sessionStorage.setItem('conecta-refresh', String(refresh.checked)); } catch { /* armazenamento opcional */ }
        });
        setInterval(() => {
            if (refresh.checked && !document.hidden && !document.querySelector('input:focus,select:focus,details[open]')) location.reload();
        }, 30000);
    }
    const search = document.querySelector('[data-account-search]');
    if (!search) return;
    const results = document.querySelector('[data-account-results]');
    let timer; let controller;
    const status = message => { const p = document.createElement('p'); p.textContent = message; results.replaceChildren(p); };
    search.addEventListener('input', () => {
        clearTimeout(timer); controller?.abort();
        const query = search.value.trim();
        if (query.length < 2) { results.replaceChildren(); return; }
        timer = setTimeout(async () => {
            controller = new AbortController();
            status('Buscando contas…');
            try {
                const url = new URL(search.dataset.url, location.origin); url.searchParams.set('busca', query);
                const response = await fetch(url, { signal: controller.signal, headers: { Accept: 'application/json' } });
                if (!response.ok) throw new Error('Falha na consulta');
                const accounts = await response.json();
                results.replaceChildren();
                if (!accounts.length) { status('Nenhuma conta encontrada. Tente outro código ou descrição.'); return; }
                accounts.forEach(account => {
                    const button = document.createElement('button'); button.type = 'button';
                    button.textContent = `${account.codigo} · ${account.descricao || 'Sem descrição'}`;
                    button.addEventListener('click', () => {
                        document.querySelector('#Destino').value = account.codigo;
                        search.value = button.textContent;
                        status('Conta selecionada. Salve o relacionamento para confirmar.');
                    });
                    results.append(button);
                });
            } catch (error) {
                if (error.name !== 'AbortError') status('Não foi possível buscar as contas. Verifique a conexão e tente novamente.');
            }
        }, 300);
    });
})();

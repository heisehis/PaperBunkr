import { useEffect, useMemo, useRef, useState, type KeyboardEvent } from 'react';

interface Entry { page: string; title: string; url: string; text: string }

function snippet(text: string, word: string) {
  const at = Math.max(0, text.toLowerCase().indexOf(word) - 40);
  return `${at ? '…' : ''}${text.slice(at, at + 120)}${text.length > at + 120 ? '…' : ''}`;
}

export default function Palette({ base }: { base: string }) {
  const dialog = useRef<HTMLDialogElement>(null);
  const [entries, setEntries] = useState<Entry[] | null>(null);
  const [failed, setFailed] = useState(false);
  const [query, setQuery] = useState('');
  const [active, setActive] = useState(0);

  const open = () => {
    if (!dialog.current || dialog.current.open) return;
    dialog.current.showModal();
    if (!entries) fetch(`${base}search.json`).then((r) => r.json()).then(setEntries).catch(() => setFailed(true));
  };

  useEffect(() => {
    const listen = (event: globalThis.KeyboardEvent) => {
      if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'k') {
        event.preventDefault();
        if (dialog.current?.open) dialog.current.close();
        else open();
      }
    };
    addEventListener('keydown', listen);
    return () => removeEventListener('keydown', listen);
  });

  const words = query.toLowerCase().split(/\s+/).filter(Boolean);
  const results = useMemo(() => {
    if (!entries) return [];
    if (!words.length) return entries.filter((e) => e.title === e.page).slice(0, 8);
    return entries
      .map((entry) => {
        const head = `${entry.page} ${entry.title}`.toLowerCase();
        const all = `${head} ${entry.text.toLowerCase()}`;
        return { entry, score: words.every((w) => all.includes(w)) ? 1 + words.filter((w) => head.includes(w)).length * 5 : 0 };
      })
      .filter((r) => r.score)
      .sort((a, b) => b.score - a.score)
      .slice(0, 8)
      .map((r) => r.entry);
  }, [entries, query]);

  const keys = (event: KeyboardEvent) => {
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      setActive((a) => (a + (event.key === 'ArrowDown' ? 1 : -1) + results.length) % Math.max(1, results.length));
    } else if (event.key === 'Escape') {
      event.preventDefault();
      dialog.current?.close();
    } else if (event.key === 'Enter' && results[active]) {
      event.preventDefault();
      dialog.current?.close();
      location.assign(results[active].url);
    }
  };

  return (
    <>
      <button type="button" className="search-open" onClick={open}>Search <kbd>Ctrl K</kbd></button>
      <dialog ref={dialog} className="palette" aria-label="Search the docs" onClick={(e) => e.target === dialog.current && dialog.current?.close()}>
        <input autoFocus type="search" value={query} placeholder="How do I…" aria-label="Search the docs" onChange={(e) => { setQuery(e.target.value); setActive(0); }} onKeyDown={keys} />
        <ul>
          {results.map((r, i) => (
            <li key={r.url}>
              <a href={r.url} className={i === active ? 'on' : ''} onMouseEnter={() => setActive(i)} onClick={() => dialog.current?.close()}>
                <b>{r.title}</b>{r.title !== r.page && <i>{r.page}</i>}
                <span>{snippet(r.text, words[0] ?? '')}</span>
              </a>
            </li>
          ))}
        </ul>
        {!results.length && <p>{failed ? 'Search could not load. Reload the page to try again.' : entries ? 'No guide mentions that.' : 'Loading…'}</p>}
      </dialog>
    </>
  );
}

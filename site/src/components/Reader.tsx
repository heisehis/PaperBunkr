import { AnimatePresence, motion, useReducedMotion } from 'motion/react';
import { useEffect, useRef, useState, type DragEvent, type KeyboardEvent } from 'react';

const IMAGE = /\.(jpe?g|png|gif|webp|avif|bmp)$/i;
const LIMIT = 400 * 1024 * 1024;

async function openComic(file: File) {
  if (!/\.(cbz|zip)$/i.test(file.name)) throw new Error('This demo opens .cbz and .zip files. The app also reads CBR and PDF.');
  if (file.size > LIMIT) throw new Error('That file is over 400 MB, which is too big for a browser tab. The app handles it.');
  const { unzip } = await import('fflate');
  const data = new Uint8Array(await file.arrayBuffer());
  const entries = await new Promise<Record<string, Uint8Array>>((resolve, reject) => {
    unzip(data, { filter: (entry) => IMAGE.test(entry.name) && !entry.name.startsWith('__MACOSX') }, (error, out) => (error ? reject(new Error('That archive could not be read. It may be damaged.')) : resolve(out)));
  });
  const names = Object.keys(entries).sort((a, b) => a.localeCompare(b, undefined, { numeric: true, sensitivity: 'base' }));
  if (!names.length) throw new Error('No pictures were found in that archive.');
  return names.map((name) => URL.createObjectURL(new Blob([entries[name] as BlobPart], { type: /\.png$/i.test(name) ? 'image/png' : /\.webp$/i.test(name) ? 'image/webp' : /\.gif$/i.test(name) ? 'image/gif' : 'image/jpeg' })));
}

export default function Reader({ library }: { library: string }) {
  const [pages, setPages] = useState<string[]>(() => [1, 3, 4, 5].map((n) => `${library}pages/${n}.jpg`));
  const [name, setName] = useState('Geiger (2024) #1, preview');
  const [index, setIndex] = useState(0);
  const [direction, setDirection] = useState(1);
  const [rtl, setRtl] = useState(false);
  const [wide, setWide] = useState(true);
  const [over, setOver] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const input = useRef<HTMLInputElement>(null);
  const reduce = useReducedMotion();

  useEffect(() => {
    const query = matchMedia('(min-width: 861px)');
    const update = () => setWide(query.matches);
    update();
    query.addEventListener('change', update);
    return () => query.removeEventListener('change', update);
  }, []);

  useEffect(() => () => pages.forEach((url) => url.startsWith('blob:') && URL.revokeObjectURL(url)), [pages]);

  const start = wide && index > 0 ? index - ((index - 1) % 2) : index;
  const shown = wide && start > 0 ? pages.slice(start, start + 2) : [pages[start]];
  const end = start + shown.length >= pages.length;

  const turn = (forward: boolean) => {
    if (forward ? end : start === 0) return;
    setDirection(forward ? 1 : -1);
    setIndex(forward ? start + shown.length : Math.max(0, start - (wide ? 2 : 1)));
  };

  const load = async (file?: File) => {
    if (!file) return;
    setBusy(true);
    setError('');
    try {
      const next = await openComic(file);
      setPages(next);
      setName(file.name);
      setIndex(0);
    } catch (problem) {
      setError(problem instanceof Error ? problem.message : 'That file could not be opened.');
    } finally {
      setBusy(false);
    }
  };

  const drop = (event: DragEvent) => {
    event.preventDefault();
    setOver(false);
    load(event.dataTransfer.files[0]);
  };

  const keys = (event: KeyboardEvent) => {
    if (event.key !== 'ArrowLeft' && event.key !== 'ArrowRight') return;
    event.preventDefault();
    turn((event.key === 'ArrowRight') !== rtl);
  };

  const side = direction * (rtl ? -1 : 1);

  return (
    <section className="block shell" id="try">
      <h2 className="title">Try it <em>right here.</em></h2>
      <p className="sub">Drop one of your own .cbz files on the reader. It opens in this tab and is never uploaded.</p>
      <div className={over ? 'reader over' : 'reader'} tabIndex={0} aria-label={`Comic reader, ${name}. Use the arrow keys to turn pages.`} onKeyDown={keys}
        onDragOver={(e) => { e.preventDefault(); setOver(true); }} onDragLeave={() => setOver(false)} onDrop={drop}>
        <div className="reader-bar">
          <strong>{name}</strong>
          <span>{shown.length > 1 ? `${start + 1}–${start + 2}` : start + 1} of {pages.length}</span>
        </div>
        <div className="reader-stage">
          <button type="button" className="zone left" aria-label={rtl ? 'Next page' : 'Previous page'} onClick={() => turn(rtl)} />
          <AnimatePresence mode="popLayout" initial={false} custom={side}>
            <motion.div className="spread" key={`${name}-${start}`} style={{ flexDirection: rtl ? 'row-reverse' : 'row' }} custom={side}
              variants={{ enter: (s: number) => ({ opacity: 0, rotateY: reduce ? 0 : s * 70, x: reduce ? 0 : s * 160 }), leave: (s: number) => ({ opacity: 0, rotateY: reduce ? 0 : s * -70, x: reduce ? 0 : s * -160 }) }}
              initial="enter" animate={{ opacity: 1, rotateY: 0, x: 0 }} exit="leave" transition={{ duration: reduce ? 0 : 0.5, ease: [0.3, 0.8, 0.2, 1] }}>
              {shown.map((src, i) => <img key={src} src={src} alt={`Page ${start + i + 1}`} draggable={false} />)}
            </motion.div>
          </AnimatePresence>
          <button type="button" className="zone right" aria-label={rtl ? 'Previous page' : 'Next page'} onClick={() => turn(!rtl)} />
          {(over || busy) && <div className="reader-veil">{busy ? 'Opening…' : 'Drop it in'}</div>}
        </div>
        <input type="range" min={0} max={pages.length - 1} value={start} aria-label="Page" dir={rtl ? 'rtl' : 'ltr'} onChange={(e) => { const value = Number(e.target.value); setDirection(value > start ? 1 : -1); setIndex(value); }} />
      </div>
      {error && <p className="reader-error" role="alert">{error}</p>}
      <div className="controls">
        <button type="button" className="btn" onClick={() => input.current?.click()}>Open your .cbz</button>
        <button type="button" className="toggle" onClick={() => turn(false)}>Previous</button>
        <button type="button" className="toggle" onClick={() => turn(true)}>Next</button>
        <button type="button" className="toggle" aria-pressed={rtl} onClick={() => setRtl(!rtl)}>Right to left</button>
        <input ref={input} type="file" accept=".cbz,.zip" hidden onChange={(e) => { load(e.target.files?.[0]); e.target.value = ''; }} />
      </div>
    </section>
  );
}

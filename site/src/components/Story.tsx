import { animate, motion, MotionConfig, useInView, useMotionValue, useReducedMotion, useScroll, useSpring, useTransform } from 'motion/react';
import { useEffect, useRef, useState, type PointerEvent } from 'react';
import Hero from './Hero';
import Reader from './Reader';

export type Shots = Record<'home' | 'library' | 'detail' | 'lists' | 'continuity' | 'insights' | 'books', string>;
type Props = { shots: Shots; downloadUrl: string; base: string; version: string };

const spring = { type: 'spring', stiffness: 140, damping: 18 } as const;

function Tape() {
  const words = ['Scan', 'Sort', 'Read', 'Track', 'Keep'];
  const run = [...words, ...words, ...words];
  const line = (key: string) => <div key={key} aria-hidden={key === 'b'}>{run.map((word, i) => <span key={i}>{word} ✦</span>)}</div>;
  return (
    <div className="band" aria-label="Scan, sort, read, track, keep">
      <div className="tape a">{line('a')}{line('b')}</div>
      <div className="tape b" aria-hidden="true">{line('a')}{line('b')}</div>
    </div>
  );
}

function Tilt({ src, alt }: { src: string; alt: string }) {
  const x = useMotionValue(0);
  const y = useMotionValue(0);
  const rotateY = useSpring(x, { stiffness: 160, damping: 16 });
  const rotateX = useSpring(y, { stiffness: 160, damping: 16 });
  const move = (event: PointerEvent<HTMLDivElement>) => {
    if (event.pointerType !== 'mouse') return;
    const r = event.currentTarget.getBoundingClientRect();
    x.set(((event.clientX - r.left) / r.width - 0.5) * 12);
    y.set((0.5 - (event.clientY - r.top) / r.height) * 10);
  };
  return (
    <motion.div className="issue-shot" style={{ rotateX, rotateY, transformPerspective: 1200 }} onPointerMove={move} onPointerLeave={() => { x.set(0); y.set(0); }}>
      <img src={src} alt={alt} width="1600" height="900" loading="lazy" />
    </motion.div>
  );
}

function Rail({ shots }: { shots: Shots }) {
  const section = useRef<HTMLElement>(null);
  const track = useRef<HTMLDivElement>(null);
  const [distance, setDistance] = useState(0);
  const { scrollYProgress } = useScroll({ target: section, offset: ['start start', 'end end'] });
  const x = useTransform(scrollYProgress, (v) => -v * distance);

  useEffect(() => {
    const measure = () => setDistance(Math.max(0, (track.current?.scrollWidth ?? 0) - innerWidth));
    const observer = new ResizeObserver(measure);
    if (track.current) observer.observe(track.current);
    addEventListener('resize', measure);
    measure();
    return () => { observer.disconnect(); removeEventListener('resize', measure); };
  }, []);

  const issues = [
    { shot: shots.library, color: '#3cc8ff', burst: 'Scan!', title: 'Point it at your folders', body: 'PaperBunkr scans CBZ, CBR and PDF comics into series and issues, with covers, filters and bulk editing.' },
    { shot: shots.detail, color: '#ff9d2e', burst: 'Pow!', title: 'See the whole run', body: 'Open a series to see what you own, what you have read and what comes next.' },
    { shot: shots.lists, color: '#7ddc6f', burst: 'Next!', title: 'Read in your order', body: 'Build reading lists and Smart Lists, then follow them issue by issue.' },
    { shot: shots.continuity, color: '#c58bff', burst: 'Boom!', title: 'Map the crossovers', body: 'Story events and continuity show how series connect across a shared universe.' },
    { shot: shots.insights, color: '#ffd23c', burst: 'Streak!', title: 'Watch your reading add up', body: 'Pages, streaks and goals, worked out on your own PC.' },
    { shot: shots.books, color: '#ff6f91', burst: 'Also!', title: 'Books belong here too', body: 'A separate shelf and reader for EPUB, PDF, FB2 and MOBI/AZW3.' },
  ];

  return (
    <section className="rail" ref={section} id="tour" aria-label="Tour of the app">
      <div className="rail-stick">
        <motion.div className="rail-track" ref={track} style={{ x }}>
          {issues.map((issue, i) => (
            <article className="issue" key={issue.title} style={{ '--c': issue.color } as React.CSSProperties}>
              <motion.div className="burst" initial={{ scale: 0, rotate: -90 }} whileInView={{ scale: 1, rotate: 0 }} transition={spring} aria-hidden="true"><span>{issue.burst}</span></motion.div>
              <Tilt src={issue.shot} alt={`PaperBunkr: ${issue.title}`} />
              <div className="issue-head"><b>#{i + 1}</b><div><h3>{issue.title}</h3><p>{issue.body}</p></div></div>
            </article>
          ))}
        </motion.div>
      </div>
    </section>
  );
}

const PANELS = [
  { x: 38, y: 70, w: 824, h: 282 },
  { x: 38, y: 368, w: 824, h: 262 },
  { x: 38, y: 645, w: 824, h: 242 },
  { x: 40, y: 902, w: 222, h: 420 },
  { x: 274, y: 904, w: 310, h: 418 },
  { x: 600, y: 903, w: 266, h: 418 },
];
const RIGHT_TO_LEFT = [0, 1, 2, 5, 4, 3];
const SHEET = { w: 900, h: 1384 };

function Guided({ library }: { library: string }) {
  const ref = useRef<HTMLDivElement>(null);
  const visible = useInView(ref, { amount: 0.5 });
  const reduce = useReducedMotion();
  const [step, setStep] = useState(0);
  const [playing, setPlaying] = useState(true);
  const [rtl, setRtl] = useState(false);
  const stops = PANELS.length + 1;
  const view = useRef<SVGSVGElement>(null);
  const current = step;
  const lit = current > 0 ? PANELS[rtl ? RIGHT_TO_LEFT[current - 1] : current - 1] : null;

  useEffect(() => {
    if (!visible || !playing || reduce) return;
    const timer = setInterval(() => setStep((s) => (s + 1) % stops), 2200);
    return () => clearInterval(timer);
  }, [visible, playing, reduce, stops]);

  useEffect(() => {
    if (!view.current) return;
    let box = [0, 0, SHEET.w, SHEET.h];
    if (current > 0) {
      const p = PANELS[rtl ? RIGHT_TO_LEFT[current - 1] : current - 1];
      const height = Math.min(SHEET.h, Math.max(p.h + 20, (p.w + 20) * (SHEET.h / SHEET.w)));
      const width = height * (SHEET.w / SHEET.h);
      const inside = (value: number, limit: number) => Math.min(Math.max(value, 0), limit);
      box = [inside(p.x + p.w / 2 - width / 2, SHEET.w - width), inside(p.y + p.h / 2 - height / 2, SHEET.h - height), width, height];
    }
    const controls = animate(view.current, { viewBox: box.join(' ') }, { duration: reduce ? 0 : 0.8, ease: [0.65, 0, 0.2, 1] });
    return () => controls.stop();
  }, [current, rtl, reduce]);

  const go = (delta: number) => { setPlaying(false); setStep((s) => (s + delta + stops) % stops); };

  return (
    <section className="block shell guided" id="reader" ref={ref}>
      <div>
        <h2 className="title">Panel by <em>panel.</em></h2>
        <p className="sub">Guided view moves through a page one panel at a time. Read right to left for manga, run spreads side by side, or scroll continuously. Try it on this page.</p>
        <div className="controls">
          <button className="btn" type="button" onClick={() => go(1)}>Next panel</button>
          <button className="toggle" type="button" onClick={() => go(-1)}>Back</button>
          <button className="toggle" type="button" aria-pressed={playing} onClick={() => setPlaying(!playing)}>Auto play</button>
          <button className="toggle" type="button" aria-pressed={rtl} onClick={() => setRtl(!rtl)}>Right to left</button>
        </div>
      </div>
      <div className="page">
        <svg ref={view} viewBox="0 0 900 1384" role="img" aria-label="A page from Geiger (2024) number 1">
          <image href={`${library}pages/4.jpg`} width="900" height="1384" />
          <path className="dim" style={{ opacity: lit ? 0.72 : 0 }} fillRule="evenodd" d={lit ? `M0 0H900V1384H0Z M${lit.x} ${lit.y}h${lit.w}v${lit.h}h${-lit.w}Z` : 'M0 0H900V1384H0Z'} />
        </svg>
      </div>
    </section>
  );
}

function Import({ base }: { base: string }) {
  const lines = ['<Book File="Saga 001.cbz">', '  <Series>Saga</Series>', '  <Number>1</Number>', '  <LastPageRead>22</LastPageRead>', '  <Rating>5</Rating>', '</Book>'];
  const spines = [['Series', '#3cc8ff', 92], ['Issues', '#ff9d2e', 100], ['Metadata', '#7ddc6f', 84], ['Progress', '#ffd23c', 96], ['Ratings', '#ff6f91', 78], ['Lists', '#c58bff', 88]] as const;
  return (
    <section className="block shell">
      <h2 className="title">Bring your <em>ComicRack.</em></h2>
      <p className="sub">Import your ComicRack Community Edition library from ComicDb.xml. Your ComicRack install is left untouched. <a href={`${base}docs/importing-from-comicrack-ce/`}>How to import</a></p>
      <div className="import">
        <div className="xml" aria-label="Sample ComicRack database entry">
          {lines.map((line, i) => <motion.pre key={i} initial={{ opacity: 0.15, x: -30 }} whileInView={{ opacity: 1, x: 0 }} viewport={{ once: true }} transition={{ delay: i * 0.12 }}>{line}</motion.pre>)}
        </div>
        <div className="shelf">
          {spines.map(([name, color, height], i) => <motion.div key={name} style={{ background: color }} initial={{ height: 0 }} whileInView={{ height: `${height}%` }} viewport={{ once: true }} transition={{ ...spring, delay: 0.5 + i * 0.1 }}><span>{name}</span></motion.div>)}
        </div>
      </div>
    </section>
  );
}

function Yours({ base }: { base: string }) {
  const promises = [
    { word: 'No account.', body: 'Install it and add your folders. There is nothing to sign up for.', color: '#3cc8ff' },
    { word: 'No server.', body: 'Your library lives on your PC. There is nothing to host or keep running.', color: '#ff9d2e' },
    { word: 'No lock-in.', body: 'Your comics stay ordinary files in your own folders, and the source code is open.', color: '#ff4b2b' },
  ];
  return (
    <section className="block shell" id="yours">
      <h2 className="title">Yours, <em>full stop.</em></h2>
      <div className="promises">
        {promises.map((promise, i) => (
          <motion.div key={promise.word} className="promise" style={{ '--c': promise.color } as React.CSSProperties} initial={{ x: i % 2 ? 80 : -80, opacity: 0.2 }} whileInView={{ x: 0, opacity: 1 }} viewport={{ once: true, amount: 0.6 }} transition={spring}>
            <strong>{promise.word}</strong>
            <p>{promise.body}</p>
          </motion.div>
        ))}
      </div>
      <p className="sub">Want details from comic databases, or your progress kept in step with a tracker? Those are optional. <a href={`${base}integrations/`}>See the integrations and credits</a></p>
    </section>
  );
}

function Finale({ downloadUrl, base, version }: { downloadUrl: string; base: string; version: string }) {
  return (
    <section className="finale">
      <h2 aria-label="Start reading">
        {'Start reading'.split(' ').map((word, w) => (
          <span key={word} style={{ display: 'block', color: w ? 'var(--amber)' : undefined }} aria-hidden="true">
            {[...word].map((letter, i) => <motion.span className="letter" key={i} initial={{ y: 140, rotate: 30, opacity: 0 }} whileInView={{ y: 0, rotate: 0, opacity: 1 }} viewport={{ once: true }} transition={{ ...spring, delay: (w * 5 + i) * 0.05 }} whileHover={{ y: -24, rotate: i % 2 ? 8 : -8 }}>{letter}</motion.span>)}
          </span>
        ))}
      </h2>
      <div className="row">
        <a className="btn" href={downloadUrl}>Download {version}</a>
        <a className="btn ghost" href={`${base}docs/`}>Read the docs</a>
      </div>
      <p className="sub" style={{ marginInline: 'auto', marginTop: 34 }}>Free and open source under AGPL-3.0, for Windows 10 or later. It is beta software, so keep backups of your library.</p>
    </section>
  );
}

export default function Story({ shots, downloadUrl, base, version }: Props) {
  const { scrollYProgress } = useScroll();
  const library = `${base}library/`;
  return (
    <MotionConfig reducedMotion="user">
      <motion.div className="progress" style={{ scaleX: scrollYProgress }} aria-hidden="true" />
      <Hero library={library} screen={shots.home} downloadUrl={downloadUrl} docsUrl={`${base}docs/`} />
      <Tape />
      <Rail shots={shots} />
      <Guided library={library} />
      <Reader library={library} />
      <Import base={base} />
      <Yours base={base} />
      <Finale downloadUrl={downloadUrl} base={base} version={version} />
    </MotionConfig>
  );
}

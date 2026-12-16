import { AnimatePresence, MotionConfig, motion, useReducedMotion, useScroll, useSpring, useTransform } from 'motion/react';
import { useEffect, useRef, useState, type ReactNode } from 'react';
import './experience.css';

type Shots = { home: string; library: string; reader: string; books: string; lists: string; detail: string; manga: string; bookDetail: string; listDetail: string; wanted: string; continuity: string };
type Props = { logo: string; art: string; shots: Shots; downloadUrl: string; releaseVersion: string; releaseUrl: string };
const REPO = 'https://github.com/heisehis/PaperBunkr';
const WIKI = `${REPO}/wiki`;
const ease = [0.22, 1, 0.36, 1] as const;

function Arrow({ diagonal = false }: { diagonal?: boolean }) {
  return <span aria-hidden="true" className="arrow-glyph">{diagonal ? '↗' : '→'}</span>;
}

function Reveal({ children, className = '', delay = 0 }: { children: ReactNode; className?: string; delay?: number }) {
  return <motion.div className={className} initial={{ opacity: 0, y: 48 }} whileInView={{ opacity: 1, y: 0 }} viewport={{ once: true, amount: 0.17 }} transition={{ duration: 0.85, delay, ease }}>{children}</motion.div>;
}

function Heading({ first, second, accent }: { first: string; second: string; accent?: string }) {
  return <h2 className="display-heading"><span>{first}</span><span>{second} {accent && <em>{accent}</em>}</span></h2>;
}

function StorySequence({ shots }: { shots: Shots }) {
  const ref = useRef<HTMLElement>(null);
  const reduce = useReducedMotion();
  const { scrollYProgress } = useScroll({ target: ref, offset: ['start start', 'end end'] });
  const firstOpacity = useTransform(scrollYProgress, [0, .22, .34], [1, 1, 0]);
  const secondOpacity = useTransform(scrollYProgress, [.26, .38, .55, .66], [0, 1, 1, 0]);
  const thirdOpacity = useTransform(scrollYProgress, [.58, .72, 1], [0, 1, 1]);
  const firstScale = useTransform(scrollYProgress, [0, .34], [1, .76]);
  const secondScale = useTransform(scrollYProgress, [.26, .42, .66], [1.2, 1, .76]);
  const thirdScale = useTransform(scrollYProgress, [.58, .76], [1.2, 1]);
  const firstRotate = useTransform(scrollYProgress, [0, .34], [-6, -18]);
  const secondRotate = useTransform(scrollYProgress, [.26, .42, .66], [12, 3, -14]);
  const thirdRotate = useTransform(scrollYProgress, [.58, .76], [14, -3]);
  const progress = useSpring(scrollYProgress, { stiffness: 90, damping: 28 });
  const frames = [
    { number: '01', title: 'FIND YOUR STORIES.', body: 'Point PaperBunkr at the folders you already own.', image: shots.home, alt: 'Current PaperBunkr Home screen with comic recommendations and recently read titles', style: { opacity: firstOpacity, scale: firstScale, rotate: firstRotate } },
    { number: '02', title: 'MAKE THEM A WORLD.', body: 'Series, covers and collections come together on your desktop.', image: shots.library, alt: 'Current PaperBunkr Library with comic series and cover art', style: { opacity: secondOpacity, scale: secondScale, rotate: secondRotate } },
    { number: '03', title: 'GET LOST IN A PAGE.', body: 'Then open a comic and let everything else disappear.', image: shots.reader, alt: 'Current PaperBunkr comic reader showing a comic page', style: { opacity: thirdOpacity, scale: thirdScale, rotate: thirdRotate } },
  ];
  return <section className="story-scroll" ref={ref} aria-label="From files to reading">
    <div className="story-stage">
      <div className="story-stage-top"><span>PAPERBUNKR / THE EXPERIENCE</span><span>SCROLL THROUGH THE STORY ↓</span></div>
      <span className="story-watermark" aria-hidden="true">OPEN<br />A WORLD.</span>
      <div className="story-frames">{frames.map((frame) => <motion.div className="story-frame" key={frame.number} style={reduce ? undefined : frame.style}>
        <div className="story-image"><img src={frame.image} alt={frame.alt} width="1368" height="768" loading="lazy" /></div>
        <div className="story-caption"><span>{frame.number} / 03</span><div><h2>{frame.title}</h2><p>{frame.body}</p></div></div>
      </motion.div>)}</div>
      <div className="story-stage-bottom"><span>YOUR FILES. YOUR MACHINE.</span><span>NO SERVER REQUIRED.</span></div>
      <motion.div className="story-progress" style={{ scaleX: progress }} aria-hidden="true" />
    </div>
  </section>;
}

function DeepDive({ shots, onOpen }: { shots: Shots; onOpen: (image: string) => void }) {
  const [active, setActive] = useState(0);
  const [direction, setDirection] = useState(1);
  const reduce = useReducedMotion();
  const chapters = [
    { label: 'A book of your own', title: 'THE NOVELS BELONG HERE TOO.', body: 'Your books get a dedicated shelf, rich details and a place to keep your reading moving.', image: shots.bookDetail, alt: 'PaperBunkr book details for Alice’s Adventures in Wonderland' },
    { label: 'Your reading order', title: 'FOLLOW THE STORY YOU CHOOSE.', body: 'Build a reading list, then see the whole run and your next issue at a glance.', image: shots.listDetail, alt: 'PaperBunkr reading list detail showing Queen in Black reading order' },
    { label: 'What comes next', title: 'KEEP AN EYE ON WHAT’S COMING.', body: 'Wanted brings upcoming releases and your pull list into one place.', image: shots.wanted, alt: 'PaperBunkr Wanted screen showing upcoming comic releases' },
    { label: 'The bigger picture', title: 'A UNIVERSE HAS A SHAPE.', body: 'Follow events and series across a continuity when your collection becomes a world.', image: shots.continuity, alt: 'PaperBunkr Continuity screen showing Earth 616 events and a timeline' },
  ];
  const go = (step: number) => { setDirection(step); setActive((current) => (current + step + chapters.length) % chapters.length); };
  const select = (index: number) => { setDirection(index > active ? 1 : -1); setActive(index); };
  return <section className="deep-dive" aria-labelledby="deep-dive-title">
    <div className="section-shell">
      <p className="section-tag">BEYOND THE SHELF <span>004</span></p>
      <div className="dive-heading"><Reveal><h2 id="deep-dive-title" className="display-heading">GO<br /><em>DEEPER.</em></h2></Reveal><Reveal><p>Open a series. Find a reading order. Follow what’s next. There’s room to explore as your collection grows.</p></Reveal></div>
      <div className="dive-stage">
        <div className="dive-image-wrap"><span className="dive-backdrop" aria-hidden="true">P/B</span><AnimatePresence mode="wait" custom={direction}>
          <motion.button key={active} className="dive-image" type="button" aria-label={`Enlarge ${chapters[active].label} screenshot`} onClick={() => onOpen(chapters[active].image)} initial={{ opacity: 0, x: reduce ? 0 : direction * 110, rotate: reduce ? 0 : direction * 7, scale: reduce ? 1 : .9 }} animate={{ opacity: 1, x: 0, rotate: -2, scale: 1 }} exit={{ opacity: 0, x: reduce ? 0 : -direction * 90, rotate: reduce ? 0 : -direction * 5, scale: reduce ? 1 : .94 }} transition={{ duration: reduce ? 0 : .6, ease }}>
            <img src={chapters[active].image} alt={chapters[active].alt} width="1368" height="768" loading="lazy" />
          </motion.button></AnimatePresence></div>
        <div className="dive-copy"><span className="dive-count">0{active + 1} <i>/</i> 0{chapters.length}</span><AnimatePresence mode="wait"><motion.div key={active} initial={{ opacity: 0, y: reduce ? 0 : 30 }} animate={{ opacity: 1, y: 0 }} exit={{ opacity: 0, y: reduce ? 0 : -20 }} transition={{ duration: reduce ? 0 : .4, ease }}><span className="dive-label">{chapters[active].label}</span><h3>{chapters[active].title}</h3><p>{chapters[active].body}</p></motion.div></AnimatePresence><div className="dive-controls"><button type="button" onClick={() => go(-1)} aria-label="Previous screen">←</button><button type="button" onClick={() => go(1)} aria-label="Next screen">→</button></div></div>
      </div>
      <div className="dive-index" aria-label="Explore more PaperBunkr screens">{chapters.map((chapter, index) => <button type="button" key={chapter.label} className={active === index ? 'active' : ''} aria-pressed={active === index} onClick={() => select(index)}><span>0{index + 1}</span><strong>{chapter.label}</strong><Arrow diagonal /></button>)}</div>
    </div>
  </section>;
}

function ThemeArtwork({ kind }: { kind: string }) {
  if (kind === 'newsprint') return <div className="art-newsprint" aria-hidden="true"><div className="news-mast"><span>THE PAPERBUNKR EDITION</span><span>VOL. 01 / LOCAL</span></div><div className="news-body"><div><small>FOLDERS BECOME WORLDS</small><strong>THE<br />LIBRARY<br />LIVES.</strong><p>Every story in its place. Every page within reach.</p></div><div className="news-medallion"><span>PB</span><i>YOUR EDITION<br />YOUR RULES</i></div></div><div className="news-bottom">PRINTED FOR THE STORIES YOU KEEP <b>✳</b> NEVER SENT TO THE CLOUD</div></div>;
  if (kind === 'arcade') return <div className="art-arcade" aria-hidden="true"><div className="arcade-top"><span>PB / PLAYER ONE</span><span>HI SCORE 001986</span></div><div className="arcade-orbit"><span>PB</span></div><div className="arcade-title"><strong>PRESS START<br />TO READ<span>.</span></strong><small>YOUR NEXT ISSUE IS WAITING ↗</small></div><div className="arcade-bottom"><span>◀</span><span>● ●</span><span>▶</span></div></div>;
  if (kind === 'blueprint') return <div className="art-blueprint" aria-hidden="true"><div className="blue-top"><span>FIG / 04</span><span>PAPERBUNKR ARCHIVE SYSTEM</span></div><div className="blue-drawing"><span className="blue-ring"><b>PB</b></span><i className="blue-line blue-line-one" /><i className="blue-line blue-line-two" /><i className="blue-line blue-line-three" /></div><strong>DESIGNED<br />TO KEEP.</strong><div className="blue-bottom"><span>LOCAL / 100%</span><span>FILED / YOUR WAY</span></div></div>;
  return <div className="art-kraft" aria-hidden="true"><div className="kraft-top"><span>THE PAPERBUNKR ARCHIVE</span><span>KEEP / 001</span></div><div className="kraft-note"><span>PROPERTY OF YOUR SHELF</span><strong>KEEP<br />THEM<br />CLOSE.</strong><i>COMICS · MANGA · BOOKS</i></div><div className="kraft-stamp">FILED<br />WITH<br />CARE</div><div className="kraft-bottom">A HOME FOR THE STORIES YOU OWN.</div></div>;
}

function MigrationFlow({ logo }: { logo: string }) {
  const rows = ['Series', 'Issues', 'Metadata', 'Reading progress'];
  return <div className="migration-flow" aria-label="ComicRack CE library data imported into PaperBunkr">
    <div className="migration-source"><span>01 / YOUR COMICRACK LIBRARY</span><div><strong>CR</strong><p><b>ComicDb.xml</b><br />Your existing library file</p></div></div>
    <div className="migration-rows">{rows.map((row, index) => <div className="migration-row" key={row}><span>{row}</span><div className="migration-track"><motion.i initial={{ scaleX: 0 }} whileInView={{ scaleX: 1 }} viewport={{ once: true, amount: .5 }} transition={{ duration: .9, delay: .15 + index * .13, ease }} /></div><b aria-hidden="true">↗</b></div>)}</div>
    <div className="migration-destination"><span>02 / YOUR NEW HOME</span><div><img src={logo} alt="" width="60" height="60" /><strong>PaperBunkr</strong></div><small>YOUR STORIES MOVE FORWARD.</small></div>
  </div>;
}

export default function Experience({ logo, art, shots, downloadUrl, releaseVersion, releaseUrl }: Props) {
  const [menuOpen, setMenuOpen] = useState(false);
  const [activeReader, setActiveReader] = useState(0);
  const [activeTheme, setActiveTheme] = useState(0);
  const [lightbox, setLightbox] = useState<string | null>(null);
  const heroRef = useRef<HTMLElement>(null);
  const closeRef = useRef<HTMLButtonElement>(null);
  const previousFocus = useRef<HTMLElement | null>(null);
  const reduce = useReducedMotion();
  const { scrollYProgress } = useScroll();
  const progress = useSpring(scrollYProgress, { stiffness: 110, damping: 30 });
  const { scrollYProgress: heroProgress } = useScroll({ target: heroRef, offset: ['start start', 'end start'] });
  const heroScreenY = useTransform(heroProgress, [0, 1], [0, reduce ? 0 : 35]);
  const ghostY = useTransform(heroProgress, [0, 1], [0, reduce ? 0 : -80]);
  const heroFade = useTransform(heroProgress, [0, 1], [1, 0.15]);
  const railX = useTransform(scrollYProgress, [0, 1], ['0%', '-18%']);

  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') { setLightbox(null); setMenuOpen(false); }
      if (lightbox && event.key === 'Tab') { event.preventDefault(); closeRef.current?.focus(); }
    };
    document.addEventListener('keydown', onKey);
    return () => document.removeEventListener('keydown', onKey);
  }, [lightbox]);

  useEffect(() => {
    if (!lightbox) return;
    previousFocus.current = document.activeElement as HTMLElement;
    closeRef.current?.focus();
    return () => previousFocus.current?.focus();
  }, [lightbox]);

  useEffect(() => {
    document.body.style.overflow = lightbox || menuOpen ? 'hidden' : '';
    return () => { document.body.style.overflow = ''; };
  }, [lightbox, menuOpen]);

  const readers = [
    { label: 'Comics', eyebrow: 'PAGE BY PAGE', title: 'EVERY PANEL, EXACTLY WHERE YOU WANT IT.', description: 'Spreads, continuous scroll, guided view, zoom and image adjustments. The comic reader is built for long sessions with the files you already own.', image: shots.reader, alt: 'Current PaperBunkr comic reader showing a comic page', formats: 'CBZ · CBR · PDF' },
    { label: 'Manga', eyebrow: 'READ YOUR WAY', title: 'RIGHT TO LEFT. CHAPTER TO CHAPTER.', description: 'Switch reading direction, scroll through long pages, and keep your place across manga series and reading lists.', image: shots.manga, alt: 'PaperBunkr manga series details for A Modern Man Who Got Transmigrated Into the Murim World', formats: 'CBZ · CBR · PDF' },
    { label: 'Books', eyebrow: 'BEYOND THE PANELS', title: 'ONE LIBRARY, MORE WAYS TO READ.', description: 'The Books section has its own reflow reader, with highlights and notes. Keep novels and comics close without forcing them into the same reading mode.', image: shots.books, alt: 'PaperBunkr Books library', formats: 'EPUB · PDF · FB2 · MOBI/AZW3' },
  ];
  const themes = [
    { name: 'Newsprint', className: 'newsprint', line: 'A LITTLE INK. A LOT OF CHARACTER.', note: 'Paper warmth and printed texture.' },
    { name: 'Arcade', className: 'arcade', line: 'TURN THE ENERGY UP.', note: 'Bright colour and playful motion.' },
    { name: 'Blueprint', className: 'blueprint', line: 'MAKE EVERY DETAIL COUNT.', note: 'Cool structure and crisp lines.' },
    { name: 'Kraft', className: 'kraft', line: 'BUILT TO FEEL TACTILE.', note: 'Earthy colour and quiet warmth.' },
  ];

  return <MotionConfig reducedMotion="user">
    <motion.div className="page-progress" style={{ scaleX: progress }} aria-hidden="true" />
    <header className="masthead">
      <a className="brand" href="#top" aria-label="PaperBunkr, back to top"><img src={logo} alt="" width="39" height="39" /><span>PaperBunkr</span></a>
      <nav className="desktop-links" aria-label="Main navigation"><a href="#experience">Experience</a><a href="#reader">Reader</a><a href="#library">Library</a><a href="#comicrack">ComicRack</a></nav>
      <a className="nav-download" href={downloadUrl}><span>Download for Windows</span><Arrow diagonal /></a>
      <button className="menu-trigger" type="button" aria-label={menuOpen ? 'Close menu' : 'Open menu'} aria-expanded={menuOpen} aria-controls="mobile-menu" onClick={() => setMenuOpen(!menuOpen)}><span /><span /></button>
    </header>
    <AnimatePresence>
      {menuOpen && <motion.nav id="mobile-menu" className="mobile-menu" aria-label="Mobile navigation" initial={{ opacity: 0, y: -20 }} animate={{ opacity: 1, y: 0 }} exit={{ opacity: 0, y: -20 }} transition={{ duration: .35, ease }}>
        {['Experience', 'Reader', 'Library', 'ComicRack'].map((name, i) => <motion.a key={name} href={`#${name === 'Experience' ? 'experience' : name.toLowerCase()}`} onClick={() => setMenuOpen(false)} initial={{ opacity: 0, x: -18 }} animate={{ opacity: 1, x: 0 }} transition={{ delay: i * .07 }}>{name}<Arrow diagonal /></motion.a>)}
        <a href={downloadUrl} onClick={() => setMenuOpen(false)}>Download for Windows<Arrow diagonal /></a>
      </motion.nav>}
    </AnimatePresence>

    <main id="main">
      <section className="hero" id="top" ref={heroRef} style={{ backgroundImage: `url("${art}")` }} aria-labelledby="hero-title">
        <div className="hero-vignette" />
        <motion.div className="hero-ghost" style={{ y: ghostY, opacity: heroFade }} aria-hidden="true">BUNKR</motion.div>
        <div className="hero-inner">
          <div className="hero-copy">
            <motion.p className="hero-kicker" initial={{ opacity: 0, x: -22 }} animate={{ opacity: 1, x: 0 }} transition={{ duration: .7, delay: .18, ease }}><span>01 / THE LOCAL COMIC BUNKR</span></motion.p>
            <h1 id="hero-title" className="hero-title" aria-label="The stories you keep.">
              {['THE', 'STORIES', 'YOU'].map((word, i) => <span className="title-line" key={word}><motion.span initial={{ y: '115%' }} animate={{ y: '0%' }} transition={{ duration: 1.05, delay: .2 + i * .12, ease }}>{word}</motion.span></span>)}
              <span className="title-line title-final"><motion.span initial={{ y: '115%' }} animate={{ y: '0%' }} transition={{ duration: 1.05, delay: .56, ease }}>KEEP<span className="period">.</span></motion.span></span>
            </h1>
            <motion.p className="hero-description" initial={{ opacity: 0, y: 22 }} animate={{ opacity: 1, y: 0 }} transition={{ duration: .75, delay: 1.05, ease }}>Your comics, manga and books. One desktop library and reader for the files you already own. Install it and start reading—no server, no account.</motion.p>
            <motion.div className="hero-cta" initial={{ opacity: 0, y: 22 }} animate={{ opacity: 1, y: 0 }} transition={{ duration: .75, delay: 1.2, ease }}><a className="round-cta" href={downloadUrl}><span className="round-icon"><Arrow /></span><span>Get PaperBunkr</span></a><a className="under-link" href="#experience">See how it works <Arrow diagonal /></a></motion.div>
          </div>
          <motion.div className="hero-product" style={{ y: heroScreenY }} initial={{ opacity: 0, x: 100, rotate: 7 }} animate={{ opacity: 1, x: 0, rotate: -3 }} transition={{ duration: 1.25, delay: .65, ease }}>
            <div className="paper-panel paper-panel-back" aria-hidden="true" /><div className="paper-panel paper-panel-front" aria-hidden="true" />
            <button className="product-window" type="button" onClick={() => setLightbox(shots.home)} aria-label="Enlarge PaperBunkr Home screenshot"><div className="window-top"><span>PB / YOUR STORIES</span><span>— □ ×</span></div><img src={shots.home} alt="Current PaperBunkr Home screen showing comic covers and reading suggestions" width="1368" height="768" /></button>
            <span className="product-index">FIG. 01 / YOUR STORIES, TOGETHER</span>
          </motion.div>
        </div>
        <div className="hero-foot"><span>FREE & OPEN SOURCE <i /> WINDOWS 10+</span><a href="#experience">SCROLL TO EXPLORE <span aria-hidden="true">↓</span></a><span>01 / 07</span></div>
      </section>

      <section className="manifesto" id="experience" aria-labelledby="manifesto-title">
        <div className="section-shell">
          <p className="section-tag">THE PREMISE <span>001</span></p>
          <Reveal><h2 id="manifesto-title" className="manifesto-title">A LIBRARY.<br />NOT A <em>SERVICE.</em></h2></Reveal>
          <div className="manifesto-grid"><Reveal className="manifesto-lead"><p>Most collections start with a folder full of stories. They deserve more than a file picker—and they shouldn’t need a web server to feel organised.</p></Reveal><Reveal className="manifesto-side" delay={.12}><p>PaperBunkr lives on your Windows PC. Add your folders. Browse your series. Open a book. Your library and reading progress stay local.</p><a href="#library" className="editorial-link">Enter the library <Arrow diagonal /></a></Reveal></div>
        </div>
        <motion.div className="manifesto-rail" style={{ x: reduce ? 0 : railX }} aria-hidden="true"><span>INSTALL</span><b>✳</b><span>ORGANISE</span><b>✳</b><span>READ</span><b>✳</b><span>REPEAT</span><b>✳</b><span>INSTALL</span></motion.div>
      </section>

      <StorySequence shots={shots} />

      <section className="reader-experience" id="reader" aria-labelledby="reader-title">
        <div className="section-shell">
          <p className="section-tag">THE READER <span>002</span></p>
          <Reveal><Heading first="READ IT" second="YOUR" accent="WAY." /></Reveal>
          <div className="reader-tabs" role="tablist" aria-label="Reading formats">{readers.map((item, i) => <button key={item.label} id={`reader-tab-${i}`} type="button" role="tab" aria-selected={activeReader === i} aria-controls="reader-panel" onClick={() => setActiveReader(i)} className={activeReader === i ? 'selected' : ''}><span>0{i + 1}</span>{item.label}{activeReader === i && <motion.i layoutId="reader-tab-line" transition={{ duration: .4, ease }} />}</button>)}</div>
          <div className="reader-layout" id="reader-panel" role="tabpanel" aria-labelledby={`reader-tab-${activeReader}`}>
            <div className="reader-copy"><AnimatePresence mode="wait"><motion.div key={activeReader} initial={{ opacity: 0, y: 26 }} animate={{ opacity: 1, y: 0 }} exit={{ opacity: 0, y: -22 }} transition={{ duration: .42, ease }}><p className="reader-eyebrow">{readers[activeReader].eyebrow}</p><h3 id="reader-title">{readers[activeReader].title}</h3><p>{readers[activeReader].description}</p><div className="format-line"><span>READS</span>{readers[activeReader].formats}</div></motion.div></AnimatePresence></div>
            <div className="reader-screen"><span className="reader-screen-ghost" aria-hidden="true">{readers[activeReader].label}</span><AnimatePresence mode="wait"><motion.button key={activeReader} type="button" onClick={() => setLightbox(readers[activeReader].image)} aria-label={`Enlarge ${readers[activeReader].label} screenshot`} style={{ transformOrigin: activeReader === 1 ? 'right center' : 'left center' }} initial={{ opacity: 0, rotateY: reduce ? 0 : activeReader === 1 ? -58 : 58, scale: reduce ? 1 : .94 }} animate={{ opacity: 1, rotateY: 0, scale: 1 }} exit={{ opacity: 0, rotateY: reduce ? 0 : activeReader === 1 ? 58 : -58, scale: reduce ? 1 : .96 }} transition={{ duration: reduce ? 0 : .72, ease }}><img src={readers[activeReader].image} alt={readers[activeReader].alt} width="1450" height="764" /></motion.button></AnimatePresence><span>CLICK TO EXPLORE <Arrow diagonal /></span></div>
          </div>
        </div>
      </section>

      <section className="library-experience" id="library" aria-labelledby="library-title">
        <div className="section-shell">
          <p className="section-tag">THE COLLECTION <span>003</span></p>
          <div className="library-head"><Reveal><h2 id="library-title" className="display-heading">A HOME FOR<br /><em>EVERY ISSUE.</em></h2></Reveal><Reveal><p>Your files become a browsable world of series, issues, collections and reading lists. Go deep with metadata, smart lists and themes when you’re ready.</p></Reveal></div>
          <div className="library-showcase"><Reveal className="library-main"><button type="button" onClick={() => setLightbox(shots.lists)} aria-label="Enlarge PaperBunkr reading lists screenshot"><img src={shots.lists} alt="PaperBunkr Reading Lists gallery" width="1450" height="764" /></button><div><span>01 / READING LISTS</span><p>Follow your own path through a collection.</p></div></Reveal><Reveal className="library-detail" delay={.18}><button type="button" onClick={() => setLightbox(shots.detail)} aria-label="Enlarge PaperBunkr series detail screenshot"><img src={shots.detail} alt="PaperBunkr series details and issues" width="1450" height="764" /></button><div><span>02 / SERIES DETAILS</span><p>Every issue, credit and character in view.</p></div></Reveal></div>
          <div className="library-feature-strip"><span>SMART LISTS</span><i /><span>METADATA</span><i /><span>READING HISTORY</span><i /><span>THEMES</span><i /><span>PLUGINS</span></div>
        </div>
      </section>

      <DeepDive shots={shots} onOpen={setLightbox} />

      <section className={`theme-experience ${themes[activeTheme].className}`} aria-labelledby="theme-title"><div className="section-shell">
        <p className="section-tag">MAKE IT YOURS <span>005</span></p>
        <Reveal><Heading first="SAME STORIES." second="YOUR" accent="STYLE." /></Reveal>
        <p className="theme-intro">Themes can change the navigation, texture and motion—not only the accent colour. Choose the atmosphere that fits your shelf.</p>
        <div className="theme-selector"><div className="theme-options" role="tablist" aria-label="Theme previews">{themes.map((theme, i) => <button key={theme.name} id={`theme-tab-${i}`} type="button" role="tab" aria-selected={activeTheme === i} aria-controls="theme-preview" onClick={() => setActiveTheme(i)}><span>0{i + 1}</span>{theme.name}<Arrow diagonal /></button>)}</div><div id="theme-preview" className="theme-preview" role="tabpanel" aria-labelledby={`theme-tab-${activeTheme}`}><AnimatePresence mode="wait"><motion.div className="theme-poster" key={activeTheme} initial={{ opacity: 0, x: 70, rotate: 7, scale: .9 }} animate={{ opacity: 1, x: 0, rotate: -2, scale: 1 }} exit={{ opacity: 0, x: -55, rotate: -8, scale: .94 }} transition={{ duration: .65, ease }}><ThemeArtwork kind={themes[activeTheme].className} /></motion.div></AnimatePresence></div></div>
        <div className="theme-caption"><span>{themes[activeTheme].name.toUpperCase()} / BUILT-IN THEME</span><strong>{themes[activeTheme].line}</strong><span>{themes[activeTheme].note}</span></div>
      </div></section>

      <section className="comicrack-experience" id="comicrack" aria-labelledby="comicrack-title"><div className="section-shell comicrack-layout"><div><p className="section-tag">FROM COMICRACK <span>006</span></p><Reveal><h2 id="comicrack-title" className="display-heading">YOUR LIBRARY<br />HAS A <em>NEW HOME.</em></h2></Reveal><Reveal><p>PaperBunkr is a ground-up ComicRack successor. Import your CE library from <code>ComicDb.xml</code>—series, issues, metadata and reading progress—without touching your ComicRack installation.</p><a className="editorial-link" href={`${WIKI}/Importing-from-ComicRack-CE`}>Read the migration guide <Arrow diagonal /></a></Reveal></div><MigrationFlow logo={logo} /></div></section>

      <section className="closing" id="download" aria-labelledby="closing-title"><div className="section-shell"><p className="section-tag">START READING <span>007</span></p><Reveal><h2 id="closing-title">THE NEXT<br /><em>CHAPTER</em><br />IS YOURS.</h2></Reveal><div className="closing-bottom"><div><p>Download the Windows installer, add your folders, and start reading. The app includes its own .NET runtime. The deeper tools are there when you want them.</p><span>FREE & OPEN SOURCE · WINDOWS 10+ · BETA</span></div><a className="closing-download" href={downloadUrl} aria-label="Download PaperBunkr for Windows"><Arrow diagonal /></a></div><div className="release-line"><span>VERSION {releaseVersion}</span><a href={releaseUrl}>Release notes <Arrow diagonal /></a><a href={REPO}>View on GitHub <Arrow diagonal /></a></div></div></section>
    </main>
    <footer className="site-footer"><div className="section-shell"><div className="footer-brand"><img src={logo} alt="" width="35" height="35" /><span>PaperBunkr</span></div><p>For the stories you keep.</p><nav aria-label="Footer"><a href={WIKI}>Guides</a><a href={`${REPO}/issues`}>Feedback</a><a href={`${REPO}/blob/master/PRIVACY.md`}>Privacy</a><a href={REPO}>GitHub</a></nav><small>Beta software. Keep backups.</small></div></footer>
    <AnimatePresence>{lightbox && <motion.div className="lightbox" role="dialog" aria-modal="true" aria-label="Screenshot preview" initial={{ opacity: 0 }} animate={{ opacity: 1 }} exit={{ opacity: 0 }} onClick={() => setLightbox(null)}><button ref={closeRef} type="button" className="lightbox-close" onClick={() => setLightbox(null)} aria-label="Close screenshot">×</button><motion.img src={lightbox} alt="Enlarged PaperBunkr interface" onClick={(event) => event.stopPropagation()} initial={{ scale: .88, opacity: 0 }} animate={{ scale: 1, opacity: 1 }} exit={{ scale: .9, opacity: 0 }} transition={{ duration: .35, ease }} /></motion.div>}</AnimatePresence>
  </MotionConfig>;
}

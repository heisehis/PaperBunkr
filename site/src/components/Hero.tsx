import { motion, useMotionValueEvent, useReducedMotion, useScroll, useTransform } from 'motion/react';
import { useEffect, useRef, useState } from 'react';
import * as THREE from 'three';

type Props = { screen: string; library: string; downloadUrl: string; docsUrl: string };

const COVERS = 10;

const clamp = (value: number) => Math.min(1, Math.max(0, value));
const ramp = (value: number, from: number, to: number) => {
  const t = clamp((value - from) / (to - from));
  return t * t * (3 - 2 * t);
};

function canvasTexture(width: number, height: number, draw: (g: CanvasRenderingContext2D) => void) {
  const canvas = document.createElement('canvas');
  canvas.width = width;
  canvas.height = height;
  draw(canvas.getContext('2d')!);
  const texture = new THREE.CanvasTexture(canvas);
  texture.colorSpace = THREE.SRGBColorSpace;
  texture.anisotropy = 8;
  return texture;
}

function cardboardTexture(label: boolean) {
  return canvasTexture(768, 384, (g) => {
    g.fillStyle = '#a9793f';
    g.fillRect(0, 0, 768, 384);
    for (let i = 0; i < 2600; i++) {
      g.fillStyle = i % 2 ? 'rgba(60,35,10,0.14)' : 'rgba(255,230,190,0.12)';
      g.fillRect((i * 197) % 768, (i * 89) % 384, 2, 9);
    }
    if (!label) return;
    g.fillStyle = '#f6ecdc';
    g.fillRect(170, 90, 428, 190);
    g.fillStyle = '#160e07';
    g.textAlign = 'center';
    g.font = '82px Anton, Impact, sans-serif';
    g.fillText('PAPERBUNKR', 384, 190, 400);
    g.font = 'bold 28px sans-serif';
    g.fillText('KEEP · READ · DO NOT BEND', 384, 244);
  });
}

function build(canvas: HTMLCanvasElement, screen: string, library: string, still: boolean, progress: () => number) {
  const renderer = new THREE.WebGLRenderer({ canvas, antialias: true, alpha: true });
  renderer.setPixelRatio(Math.min(devicePixelRatio, 2));
  const scene = new THREE.Scene();
  const camera = new THREE.PerspectiveCamera(38, 1, 0.1, 100);
  scene.add(new THREE.AmbientLight(0xffffff, 1.5));
  const key = new THREE.DirectionalLight(0xffe0bb, 1.9);
  key.position.set(4, 8, 6);
  scene.add(key);
  const rim = new THREE.PointLight(0x3cc8ff, 40, 30);
  rim.position.set(-6, 2, -2);
  scene.add(rim);

  const rig = new THREE.Group();
  scene.add(rig);

  const box = new THREE.Group();
  const plain = new THREE.MeshStandardMaterial({ map: cardboardTexture(false), roughness: 1 });
  const labelled = new THREE.MeshStandardMaterial({ map: cardboardTexture(true), roughness: 1 });
  const wall = (w: number, h: number, d: number, x: number, y: number, z: number, front?: THREE.Material) => {
    const mesh = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), front ? [plain, plain, plain, plain, front, plain] : plain);
    mesh.position.set(x, y, z);
    box.add(mesh);
  };
  wall(2.9, 1.45, 0.08, 0, -0.62, 2.3, labelled);
  wall(2.9, 1.7, 0.08, 0, -0.5, -2.3);
  wall(0.08, 1.55, 4.6, -1.45, -0.57, 0);
  wall(0.08, 1.55, 4.6, 1.45, -0.57, 0);
  wall(2.9, 0.08, 4.6, 0, -1.36, 0);
  rig.add(box);

  const geometry = new THREE.BoxGeometry(1.5, 2.25, 0.025);
  const edge = new THREE.MeshStandardMaterial({ color: 0xece0c8 });
  const artLoader = new THREE.TextureLoader();
  const covers = Array.from({ length: COVERS }, (_, i) => {
    const map = artLoader.load(`${library}covers/${i}.jpg`);
    map.colorSpace = THREE.SRGBColorSpace;
    map.anisotropy = 8;
    return new THREE.MeshStandardMaterial({ map, roughness: 0.55 });
  });
  const count = 44;
  const comics = Array.from({ length: count }, (_, i) => {
    const cover = covers[i % covers.length];
    const mesh = new THREE.Mesh(geometry, [edge, edge, edge, edge, cover, cover]);
    mesh.userData = { home: new THREE.Vector3(((i * 7) % 5) * 0.025 - 0.05, -0.17 + ((i * 13) % 7) * 0.016, 2.1 - (i / count) * 4.2), lift: 0, held: 0 };
    rig.add(mesh);
    return mesh;
  });

  const hero = new THREE.Group();
  const loader = new THREE.TextureLoader();
  const shot = loader.load(screen);
  shot.colorSpace = THREE.SRGBColorSpace;
  shot.anisotropy = 8;
  const wide = 4.8;
  const tall = 2.7;
  const inside = new THREE.Mesh(new THREE.PlaneGeometry(wide, tall), new THREE.MeshBasicMaterial({ map: shot }));
  const hinge = new THREE.Group();
  const lid = canvasTexture(960, 540, (g) => {
    g.fillStyle = '#ff9d2e';
    g.fillRect(0, 0, 960, 540);
    g.fillStyle = 'rgba(255,75,43,0.55)';
    for (let y = 0; y < 540; y += 20) for (let x = 0; x < 960; x += 20) {
      g.beginPath();
      g.arc(x, y, clamp(x / 960) * 9, 0, Math.PI * 2);
      g.fill();
    }
    g.fillStyle = '#170c02';
    g.font = '190px Anton, Impact, sans-serif';
    g.textAlign = 'center';
    g.fillText('ISSUE ONE', 480, 320);
    g.font = 'bold 34px sans-serif';
    g.fillText('YOUR LIBRARY BEGINS', 480, 400);
  });
  const front = new THREE.Mesh(new THREE.PlaneGeometry(wide, tall), new THREE.MeshBasicMaterial({ map: lid, side: THREE.DoubleSide }));
  front.position.x = wide / 2;
  hinge.position.set(-wide / 2, 0, 0.03);
  hinge.add(front);
  hero.add(inside, hinge);
  scene.add(hero);

  const dustGeometry = new THREE.BufferGeometry();
  const dust = new Float32Array(900);
  for (let i = 0; i < 900; i++) dust[i] = (((Math.sin(i * 127.1) * 43758.5453) % 1) * 2) * (i % 3 === 2 ? 5 : 9);
  dustGeometry.setAttribute('position', new THREE.BufferAttribute(dust, 3));
  const specks = new THREE.Points(dustGeometry, new THREE.PointsMaterial({ color: 0xffb765, size: 0.035, transparent: true, opacity: 0.8 }));
  scene.add(specks);

  const pointer = new THREE.Vector2(9, 9);
  let picked: THREE.Object3D | null = null;
  let pointed: THREE.Object3D | null = null;
  const pick = () => { picked = picked ? null : pointed; };
  canvas.addEventListener('click', pick);
  const eased = new THREE.Vector2();
  const ray = new THREE.Raycaster();
  const move = (event: PointerEvent) => {
    const r = canvas.getBoundingClientRect();
    pointer.set(((event.clientX - r.left) / r.width) * 2 - 1, -(((event.clientY - r.top) / r.height) * 2 - 1));
  };
  addEventListener('pointermove', move, { passive: true });
  canvas.addEventListener('pointerdown', move);

  let aspect = 1;
  const resize = () => {
    const { clientWidth: w, clientHeight: h } = canvas;
    aspect = w / h;
    renderer.setSize(w, h, false);
    camera.aspect = aspect;
    camera.updateProjectionMatrix();
  };
  const observer = new ResizeObserver(resize);
  observer.observe(canvas);
  resize();

  const target = new THREE.Vector3();
  const started = performance.now();
  let smooth = progress();

  const frame = () => {
    const time = still ? 0 : (performance.now() - started) / 1000;
    smooth += (progress() - smooth) * 0.1;
    const burst = ramp(smooth, 0.1, 0.42);
    const clear = ramp(smooth, 0.52, 0.68);
    const arrive = ramp(smooth, 0.56, 0.74);
    const open = ramp(smooth, 0.76, 0.94);
    const narrow = aspect < 1;
    if (pointer.x < 8) eased.lerp(pointer, 0.05);

    camera.position.set(eased.x * 0.5, 2.3 * (1 - burst) + eased.y * 0.35, (narrow ? 14.5 : 9.6) + burst * 2 - arrive * 1.2);
    camera.lookAt(0, 0, 0);

    const side = narrow ? 0 : 2.4 * (1 - ramp(smooth, 0.05, 0.25));
    rig.position.set(side, narrow ? -3.3 * (1 - burst) : -0.15, 0);
    rig.rotation.y = -0.62 * (1 - burst) + Math.sin(time * 0.4) * 0.04 + eased.x * 0.08;
    box.position.y = -burst * 7;
    box.visible = burst < 0.98;

    ray.setFromCamera(pointer, camera);
    const hovered = burst < 0.05 ? ray.intersectObjects(comics)[0]?.object : undefined;
    pointed = hovered ?? null;
    if (burst >= 0.05) picked = null;
    canvas.style.cursor = picked || hovered ? 'pointer' : 'auto';
    rig.updateMatrixWorld();
    const held = rig.worldToLocal(new THREE.Vector3(narrow ? 0 : 2.1, narrow ? -0.4 : 1.15, narrow ? 6.5 : 3.8));

    comics.forEach((comic, i) => {
      const { home } = comic.userData;
      comic.userData.held += ((comic === picked ? 1 : 0) - comic.userData.held) * 0.1;
      comic.userData.lift += ((comic === hovered ? 1 : 0) - comic.userData.lift) * 0.15;
      const wave = Math.max(0, Math.sin(time * 1.6 - i * 0.28)) ** 8 * 0.18;
      const angle = i * 0.55 + time * 0.18 + smooth * 5;
      const radius = 2.6 + (i % 5) * 0.75 + clear * 11;
      target.set(Math.cos(angle) * radius, ((i / count) - 0.5) * 8 + Math.sin(time + i) * 0.15, Math.sin(angle) * radius - 1.5);
      const each = clamp((burst - (i / count) * 0.35) / 0.65);
      comic.position.lerpVectors(home, target, each);
      comic.position.y += comic.userData.lift * 1.1 + wave * (1 - each) + Math.sin(each * Math.PI) * 2;
      comic.rotation.set(each * Math.sin(i) * 0.5 - 0.06 * (1 - each), each * (Math.PI / 2 - angle), each * Math.cos(i * 2) * 0.35);
      const grip = comic.userData.held * (1 - each);
      if (grip > 0.001) {
        comic.position.lerp(held, grip);
        comic.position.y += Math.sin(grip * Math.PI) * 1.4;
        comic.rotation.y += grip * (Math.PI * 2 - rig.rotation.y + eased.x * 0.4);
        comic.rotation.x += grip * (0.06 - eased.y * 0.25);
      }
      comic.visible = clear < 0.99;
    });

    const fit = Math.min(1, aspect / 1.35);
    hero.visible = arrive > 0.001;
    hero.scale.setScalar((0.15 + arrive * 0.85) * (narrow ? fit * 1.05 : Math.min(1.55, aspect * 0.8)));
    hero.position.set(0, (1 - arrive) * -5 + 0.4, 1.5);
    hero.rotation.set(eased.y * -0.06, (1 - arrive) * Math.PI * 2 + eased.x * 0.1, 0);
    hinge.rotation.y = -open * Math.PI * 0.97;
    hinge.visible = open < 0.985;

    specks.rotation.y = time * 0.03 + smooth * 1.2;
    renderer.render(scene, camera);
  };

  const visibility = new IntersectionObserver(([entry]) => renderer.setAnimationLoop(entry.isIntersecting ? frame : null));
  visibility.observe(canvas);

  return () => {
    removeEventListener('pointermove', move);
    canvas.removeEventListener('pointerdown', move);
    canvas.removeEventListener('click', pick);
    observer.disconnect();
    visibility.disconnect();
    renderer.setAnimationLoop(null);
    renderer.dispose();
  };
}

export default function Hero({ screen, library, downloadUrl, docsUrl }: Props) {
  const section = useRef<HTMLElement>(null);
  const canvas = useRef<HTMLCanvasElement>(null);
  const progress = useRef(0);
  const [failed, setFailed] = useState(false);
  const reduce = useReducedMotion();
  const { scrollYProgress } = useScroll({ target: section, offset: ['start start', 'end end'] });
  useMotionValueEvent(scrollYProgress, 'change', (value) => { progress.current = reduce ? 0 : value; });

  const intro = useTransform(scrollYProgress, [0, 0.1], [1, 0]);
  const introY = useTransform(scrollYProgress, [0, 0.1], [0, -120]);
  const introShow = useTransform(intro, (v) => (v < 0.05 ? 'hidden' : 'visible'));
  const first = useTransform(scrollYProgress, [0.16, 0.24, 0.42, 0.5], [0, 1, 1, 0]);
  const firstScale = useTransform(scrollYProgress, [0.16, 0.5], [0.7, 1.15]);
  const second = useTransform(scrollYProgress, [0.86, 0.95], [0, 1]);
  const secondY = useTransform(scrollYProgress, [0.86, 0.95], [60, 0]);

  useEffect(() => {
    let dispose: (() => void) | undefined;
    let cancelled = false;
    document.fonts.load('64px Anton').catch(() => undefined).then(() => {
      if (cancelled || !canvas.current) return;
      try {
        dispose = build(canvas.current, screen, library, matchMedia('(prefers-reduced-motion: reduce)').matches, () => progress.current);
      } catch {
        setFailed(true);
      }
    });
    return () => { cancelled = true; dispose?.(); };
  }, [screen, library]);

  return (
    <section className="hero" ref={section} aria-label="PaperBunkr">
      <div className="hero-stick">
        <div className="hero-rays" aria-hidden="true" />
        {failed ? <img src={screen} alt="PaperBunkr Home screen" style={{ position: 'absolute', right: '-10%', top: '20%', width: '62%' }} /> : <canvas ref={canvas} aria-hidden="true" />}
        <motion.div className="hero-copy" style={reduce ? undefined : { opacity: intro, y: introY, visibility: introShow }}>
          <div className="shell" style={{ width: '100%' }}>
            <h1><span className="word"><span>Open the</span></span><span className="word"><span>box.</span></span></h1>
            <p className="hero-lede">Your comics, manga and books in one Windows library and reader. It runs on your PC. No server, no account. Go on, pull a comic out of the box.</p>
            <div className="row">
              <a className="btn" href={downloadUrl}>Download for Windows</a>
              <a className="btn ghost" href={docsUrl}>Read the docs</a>
            </div>
          </div>
        </motion.div>
        {!reduce && <>
          <motion.p className="beat" style={{ opacity: first, scale: firstScale }}>Every issue you own</motion.p>
          <motion.p className="beat" style={{ opacity: second, y: secondY }}>One place to read it</motion.p>
          <motion.span className="hint" style={{ opacity: intro }}>Scroll ↓</motion.span>
        </>}
      </div>
    </section>
  );
}

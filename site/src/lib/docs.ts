import { Marked } from 'marked';

const files = import.meta.glob('../../../wiki/*.md', { query: '?raw', import: 'default', eager: true }) as Record<string, string>;

const GROUPS: [string, string[]][] = [
  ['Start here', ['Installation', 'Getting-Started', 'Importing-from-ComicRack-CE']],
  ['Read', ['Reading', 'Books-EPUB-and-PDF', 'Keyboard-Shortcuts']],
  ['Organise', ['The-Library', 'Metadata-and-Editing', 'Scraping-and-Organizing', 'Smart-Lists', 'Reading-Lists', 'Comparing-Duplicates', 'Story-Events-and-Relations']],
  ['Connect and customise', ['Trackers', 'Home-Dashboard-and-Recommendations', 'Insights', 'Preferences', 'Plugins']],
  ['Help', ['Troubleshooting']],
];

const base = import.meta.env.BASE_URL.replace(/\/?$/, '/');
const known = new Set(GROUPS.flatMap(([, names]) => names));

const slugify = (text: string) => text.toLowerCase().replace(/<[^>]+>/g, '').replace(/&[a-z]+;/g, '').replace(/[^\p{L}\p{N}\s_-]/gu, '').trim().replace(/\s/g, '-');

export interface Doc {
  name: string;
  slug: string;
  group: string;
  title: string;
  summary: string;
  html: string;
  text: string;
  headings: { id: string; text: string; depth: number }[];
}

function source(name: string) {
  return (files[`../../../wiki/${name}.md`] ?? '')
    .split('\n')
    .filter((line) => !line.includes('Getting-Comics-Automatically') && !line.startsWith('Downloaded issues (see Acquisition)'))
    .join('\n');
}

function rewrite(href: string) {
  if (/^(https?:|mailto:|#)/.test(href)) return href;
  const [page, hash] = href.split('#');
  const name = page.replace(/\.md$/, '');
  if (known.has(name)) return `${base}docs/${name.toLowerCase()}/${hash ? `#${hash}` : ''}`;
  if (name === 'Home') return `${base}docs/`;
  return `https://github.com/heisehis/PaperBunkr/wiki/${href}`;
}

function render(name: string, group: string): Doc {
  const markdown = source(name);
  const headings: Doc['headings'] = [];
  const marked = new Marked({
    renderer: {
      heading({ tokens, depth }) {
        const inner = this.parser.parseInline(tokens);
        const text = inner.replace(/<[^>]+>/g, '');
        const id = slugify(text);
        if (depth === 2 || depth === 3) headings.push({ id, text, depth });
        return `<h${depth} id="${id}">${inner}</h${depth}>`;
      },
      link({ href, tokens }) {
        return `<a href="${rewrite(href)}">${this.parser.parseInline(tokens)}</a>`;
      },
    },
  });
  const html = (marked.parse(markdown) as string).replace(/<table>/g, '<div class="table"><table>').replace(/<\/table>/g, '</table></div>');
  const title = markdown.match(/^# (.+)$/m)?.[1] ?? name.replace(/-/g, ' ');
  const plain = (line: string) => line.replace(/\[([^\]]+)\]\([^)]+\)/g, '$1').replace(/[*`_>]/g, '');
  const paragraph = markdown.split(/\r?\n\r?\n/).find((block) => /^[A-Za-z*]/.test(block.trim())) ?? '';
  const first = plain(paragraph.replace(/\s+/g, ' ').trim());
  const summary = first.length > 130 ? `${first.slice(0, first.lastIndexOf(' ', 127))}…` : first;
  return { name, slug: name.toLowerCase(), group, title, summary, html, text: plain(markdown).toLowerCase(), headings };
}

export const DOCS: Doc[] = GROUPS.flatMap(([group, names]) => names.map((name) => render(name, group)));
export const DOC_GROUPS = GROUPS.map(([group]) => ({ group, docs: DOCS.filter((doc) => doc.group === group) }));

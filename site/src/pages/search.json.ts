import { DOCS } from '../lib/docs';

const base = import.meta.env.BASE_URL.replace(/\/?$/, '/');

export function GET() {
  const entries = DOCS.flatMap((doc) => {
    const url = `${base}docs/${doc.slug}/`;
    const sections = doc.html.split(/(?=<h[23] id=")/);
    return sections.map((section) => {
      const heading = section.match(/^<h[23] id="([^"]*)">(.*?)<\/h[23]>/);
      const text = section.replace(/^<h[23].*?<\/h[23]>/, '').replace(/<[^>]+>/g, ' ').replace(/&#39;/g, "'").replace(/&quot;/g, '"').replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/&amp;/g, '&').replace(/\s+/g, ' ').trim();
      return { page: doc.title, title: heading ? heading[2].replace(/<[^>]+>/g, '') : doc.title, url: heading ? `${url}#${heading[1]}` : url, text };
    });
  });
  return new Response(JSON.stringify(entries), { headers: { 'Content-Type': 'application/json' } });
}

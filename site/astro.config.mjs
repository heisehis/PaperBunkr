// @ts-check
import { defineConfig } from 'astro/config';
import sitemap from '@astrojs/sitemap';
import react from '@astrojs/react';

// Served from GitHub Pages as a project site, so every URL lives under /PaperBunkr.
export default defineConfig({
  site: 'https://heisehis.github.io',
  base: '/PaperBunkr',
  trailingSlash: 'always',
  integrations: [sitemap({ lastmod: new Date() }), react()],
  devToolbar: { enabled: false },
  vite: {
    optimizeDeps: {
      include: ['react', 'react-dom', 'react-dom/client', 'react/jsx-runtime', 'react/jsx-dev-runtime', 'motion/react', 'three', 'fflate'],
    },
  },
});

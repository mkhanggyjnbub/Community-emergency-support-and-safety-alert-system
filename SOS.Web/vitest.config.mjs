
import { defineConfig } from 'vitest/config';

export default defineConfig({
  test: {
    include: ['**/*.{test,spec}.{js,mjs,cjs,ts,tsx,jsx}'],
    environment: 'node',
    coverage: {
      exclude: ['**/node_modules/**', 'js/vendor/**'],
    },
  },
});

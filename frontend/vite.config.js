import { defineConfig } from 'vite';

// Las pantallas corren en http://localhost:5173 y la API en http://localhost:5080.
// El proxy hace que el navegador vea las dos en el mismo lugar: un pedido a /api/... lo
// recibe Vite y se lo pasa a la API. Así no hace falta CORS mientras se programa.
// Si la API corre en otro puerto, cambiá API_URL (por ejemplo: API_URL=http://localhost:5000 npm run dev).
const api = process.env.API_URL ?? 'http://localhost:5080';

export default defineConfig({
  server: {
    port: 5173,
    proxy: { '/api': { target: api, changeOrigin: true } },
  },
  preview: {
    port: 5173,
    proxy: { '/api': { target: api, changeOrigin: true } },
  },
});

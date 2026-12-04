// ng serve proxy: /api/healthz reaches the backend at /healthz, like nginx in the container.
export default {
  '/api/': {
    target: process.env.BACKEND_URL ?? 'http://localhost:5200',
    pathRewrite: { '^/api': '' },
    changeOrigin: true,
  },
};

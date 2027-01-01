const target = process.env.API_HTTP;
if (!target) {
  throw new Error('API_HTTP is not configured. Run the frontend through Aspire.');
}

module.exports = {
  '/api/**': { target, changeOrigin: true },
};

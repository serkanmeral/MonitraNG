const https = require('https');
const { getDefaultConfig } = require('expo/metro-config');

// The office server certificate is not in Node's trust store.
const upstreamAgent = new https.Agent({ rejectUnauthorized: false });

const config = getDefaultConfig(__dirname);
const proxyPrefix = '/monitra-proxy';

config.server = {
  ...config.server,
  enhanceMiddleware: (middleware) => {
    return (req, res, next) => {
      const requestUrl = req.url || '';
      if (!requestUrl.startsWith(proxyPrefix)) {
        return middleware(req, res, next);
      }

      const path = requestUrl.slice(proxyPrefix.length) || '/';
      if (!path.startsWith('/api/') && !path.startsWith('/extensions/')) {
        res.writeHead(403, { 'Content-Type': 'text/plain' });
        res.end('forbidden');
        return;
      }

      const rawTarget = req.headers['x-monitra-server'];
      const targetText = Array.isArray(rawTarget) ? rawTarget[0] : rawTarget;
      let target;
      try {
        target = new URL(targetText || '');
      } catch {
        target = null;
      }
      if (!target || target.protocol !== 'https:') {
        res.writeHead(400, { 'Content-Type': 'application/json' });
        res.end(JSON.stringify({ error: 'https server required' }));
        return;
      }

      const destination = new URL(path, target.origin);
      const chunks = [];
      req.on('data', (chunk) => chunks.push(chunk));
      req.on('end', () => {
        const body = Buffer.concat(chunks);
        const headers = { host: destination.host };
        if (req.headers['content-type']) {
          headers['content-type'] = req.headers['content-type'];
        }
        if (req.headers.authorization) {
          headers.authorization = req.headers.authorization;
        }
        if (body.length > 0) {
          headers['content-length'] = String(body.length);
        }

        const upstream = https.request(
          {
            protocol: destination.protocol,
            hostname: destination.hostname,
            port: destination.port || 443,
            path: `${destination.pathname}${destination.search}`,
            method: req.method,
            headers,
            agent: upstreamAgent,
          },
          (upstreamResponse) => {
            res.writeHead(upstreamResponse.statusCode || 502, {
              'content-type': upstreamResponse.headers['content-type'] || 'application/json',
            });
            upstreamResponse.pipe(res);
          },
        );
        upstream.on('error', (error) => {
          if (!res.headersSent) {
            res.writeHead(502, { 'Content-Type': 'application/json' });
          }
          res.end(JSON.stringify({ error: `Sunucuya ulaşılamadı. ${error.code || error.message}` }));
        });
        upstream.end(body);
      });
    };
  },
};

module.exports = config;

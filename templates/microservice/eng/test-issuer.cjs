// Disposable HTTPS discovery and signing keys for the isolated Docker network only.
const { createServer } = require('node:https');
const { readFileSync, writeFileSync } = require('node:fs');
const { generateKeyPairSync, sign } = require('node:crypto');
const { privateKey, publicKey } = generateKeyPairSync('rsa', { modulusLength: 2048 });
const issuer = 'https://issuer:8443';
const kid = 'smoke';
const keys = [{ ...publicKey.export({ format: 'jwk' }), kid, use: 'sig', alg: 'RS256' }];
const encode = value => Buffer.from(JSON.stringify(value)).toString('base64url');
const now = Math.floor(Date.now() / 1000);
const body = encode({ alg: 'RS256', typ: 'at+jwt', kid }) + '.' +
    encode({ iss: issuer, aud: 'smoke', sub: 'test', scope: 'items.read items.write', iat: now, exp: now + 600 });
const token = body + '.' + sign('sha256', Buffer.from(body), privateKey).toString('base64url');
createServer({ key: readFileSync('/tls/key'), cert: readFileSync('/tls/cert') }, (req, res) => {
    res.setHeader('Content-Type', 'application/json');
    if (req.url === '/.well-known/openid-configuration')
        res.end(JSON.stringify({ issuer, jwks_uri: issuer + '/keys' }));
    else if (req.url === '/keys')
        res.end(JSON.stringify({ keys }));
    else
        res.writeHead(404).end();
}).listen(8443, '0.0.0.0', () => writeFileSync('/tmp/token', token, { mode: 0o600 }));

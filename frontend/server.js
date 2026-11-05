const http = require('http');
const fs = require('fs');
const path = require('path');

const PORT = process.env.PORT || 8080;
const ROOT = __dirname;

const server = http.createServer((req, res) => {
    const requestedPath = decodeURIComponent(
        (req.url || '/').split('?')[0]
    );

    const filePath = path.join(
        ROOT,
        requestedPath === '/' ? 'index.html' : requestedPath
    );

    if (!filePath.startsWith(ROOT + path.sep) &&
        filePath !== path.join(ROOT, 'index.html')) {
        res.writeHead(403);
        return res.end('Forbidden');
    }

    fs.readFile(filePath, (err, content) => {
        if (err) {
            res.writeHead(404);
            return res.end('Not found');
        }

        const ext = path.extname(filePath);
        const types = {
            '.html': 'text/html',
            '.css': 'text/css',
            '.js': 'application/javascript',
            '.json': 'application/json'
        };

        res.writeHead(200, {
            'Content-Type': types[ext] || 'application/octet-stream'
        });
        res.end(content);
    });
});

server.listen(PORT, '0.0.0.0', () => {
    console.log(`ChatApp frontend listening on port ${PORT}`);
});

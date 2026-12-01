const { chromium } = require('playwright');
(async () => {
  const names = process.argv.slice(2);
  const b = await chromium.launch();
  const p = await b.newPage({ viewport: { width: 256, height: 256 }, deviceScaleFactor: 1 });
  for (const n of names) {
    await p.goto('file://' + process.cwd() + '/' + n + '.svg');
    await p.screenshot({ path: n + '.png', omitBackground: true });
  }
  await b.close();
})();

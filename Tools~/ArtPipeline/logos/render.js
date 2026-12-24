// Renders the opening logos into Assets/OODA/Resources/Logos/ at twice their drawn size, on a clear background.
//   RejoinCo.png:    the Lost Wingman Rejoin Co. logo, "On navy" from Kenny's Rejoin Co logo mockups canvas
//                    (lostwingman.svg, with "Rejoin Co." set in Exo 2 Extra Bold Italic beside an orange bar)
//   FurballLogo.png: the FURBALL! app logo from the same canvas (furball9.svg, "Clean cloud")
// Run with Node and Playwright from this folder: node render.js. It loads Exo 2 from Google Fonts, so it needs the
// network; it prints true when the font loaded.
const path = require('path');
const { chromium } = require('playwright');
const out = path.join(__dirname, '..', '..', '..', 'Assets', 'OODA', 'Resources', 'Logos');
(async () => {
  const browser = await chromium.launch();
  const page = await browser.newPage({ deviceScaleFactor: 2 });
  await page.goto('file://' + path.join(__dirname, 'render.html'));
  await page.evaluate(() => document.fonts.ready);
  await page.waitForTimeout(500);
  console.log(await page.evaluate(() => document.fonts.check("italic 800 44px 'Exo 2'")));
  await (await page.$('#rc')).screenshot({ path: path.join(out, 'RejoinCo.png'), omitBackground: true });
  await (await page.$('#fb')).screenshot({ path: path.join(out, 'FurballLogo.png'), omitBackground: true });
  await browser.close();
})();

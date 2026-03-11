const { chromium } = require('playwright');

(async () => {
  const browser = await chromium.launch();
  const page = await browser.newPage();
  
  try {
    console.log('Navigating to page...');
    await page.goto('http://localhost:5130/lich-su-ton-kho', { waitUntil: 'networkidle' });
    console.log('Page loaded, taking screenshot...');
    await page.screenshot({ path: '/c/Users/ThinNguyen/source/chicken-pos/artifacts/lich-su-kho-v2.png', fullPage: true });
    console.log('Screenshot saved successfully to /c/Users/ThinNguyen/source/chicken-pos/artifacts/lich-su-kho-v2.png');
  } catch (error) {
    console.error('Error:', error.message);
    process.exit(1);
  } finally {
    await browser.close();
  }
})();

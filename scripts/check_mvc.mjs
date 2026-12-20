import { chromium } from 'playwright';

const browser = await chromium.launch({ executablePath: 'C:/Program Files/Google/Chrome/Application/chrome.exe', headless: true });
const page = await browser.newPage();
const errors = [];
page.on('pageerror', error => errors.push(error.message));
const base = process.env.AGRO_WEB_BASE || 'http://127.0.0.1:8080';
const name = `Проверка MVC ${Date.now()}`;

try {
  await page.goto(`${base}/mvc/dashboard`);
  if (!page.url().includes('/mvc/login')) throw new Error('Страница доступна без входа');
  await page.locator('[name=email]').fill(process.env.AGRO_TEST_USER);
  await page.locator('[name=password]').fill(process.env.AGRO_TEST_PASSWORD);
  await page.getByRole('button', { name: 'Войти' }).click();
  await page.waitForURL('**/mvc/dashboard');
  await page.getByRole('link', { name: 'Сотрудники' }).click();
  await page.getByRole('link', { name: 'Добавить сотрудника' }).click();
  await page.locator('[name=password][autocomplete=new-password]').waitFor();
  async function checkNameFields() {
    const fields = page.locator('.employee-form');
    for (const name of ['LastName', 'FirstName', 'MiddleName']) {
      const input = fields.locator(`[name="${name}"]`);
      await input.waitFor();
      if (await input.evaluate(node => node.required) !== (name !== 'MiddleName')) {
        throw new Error('Проверьте обязательность поля ' + name);
      }
    }
  }
  await checkNameFields();
  await page.locator('.back-button svg').click();
  await page.waitForURL('**/mvc/employees');
  if (await page.locator('.employees tbody tr').count()) {
    await page.locator('.employees a').first().click();
    await checkNameFields();
    if (await page.locator('[name=password]').count()) throw new Error('В редактировании есть поле пароля');
  }
  const csrfResponse = await page.request.post(`${base}/mvc/catalog/crop`, { form: { name: 'csrf-check' } });
  if (csrfResponse.status() !== 400) throw new Error('Запрос без защитного токена не отклонён');
  for (const route of ['fields', 'catalog', 'analytics', 'map']) {
    const response = await page.goto(`${base}/mvc/${route}`);
    if (!response.ok()) throw new Error(`${route}: ${response.status()}`);
  }
  for (const viewport of [{ width: 1440, height: 900 }, { width: 1366, height: 768 }]) {
    await page.setViewportSize(viewport);
    for (const route of ['dashboard', 'fields', 'catalog', 'analytics', 'map', 'experiments', 'employees']) {
      await page.goto(`${base}/mvc/${route}`);
      if (/[\u00b7\u2014\u2190\u2192]/.test(await page.locator('body').innerText())) throw new Error('Старые разделители на странице ' + route);
      const overflow = await page.evaluate(() => document.body.scrollWidth > document.documentElement.clientWidth);
      if (overflow) throw new Error(`${viewport.width}: горизонтальная прокрутка на странице ${route}`);
    }
  }
  await page.goto(`${base}/mvc/catalog`);
  const form = page.locator('form[action="/mvc/catalog/crop"]').first();
  await page.getByText('Добавить культуру', { exact: true }).click();
  await form.locator('[name=name]').fill(name);
  await form.locator('button').click();
  const entry = page.locator('details').filter({ has: page.locator('summary', { hasText: name }) });
  await entry.waitFor();
  page.once('dialog', dialog => dialog.accept());
  await entry.locator('summary').click();
  await entry.getByRole('button', { name: 'Удалить' }).click();
  if (await page.getByText(name, { exact: true }).count()) throw new Error('Культура не удалена');

  await page.goto(`${base}/mvc/map?draw=1`);
  const map = page.locator('#field-map');
  const bounds = await map.boundingBox();
  for (const [x, y] of [[.25, .25], [.38, .25], [.38, .38], [.25, .38], [.25, .25]]) {
    await page.mouse.click(bounds.x + bounds.width * x, bounds.y + bounds.height * y, { delay: 100 });
  }
  await page.locator('#field-form:not([hidden])').waitFor();
  await page.locator('#field-form [name=name]').fill(name);
  await page.locator('#field-form [name=location]').fill('Проверка');
  await page.locator('#field-form button[type=submit], #field-form button:not([type])').first().click();
  await page.waitForURL('**/mvc/map?field=*');
  const originalGeometry = await page.locator('#field-data > div').evaluateAll((elements, fieldName) => elements.find(element => element.dataset.name === fieldName).dataset.geometry, name);
  await page.getByRole('button', { name: 'Редактировать' }).click();
  await page.locator('#field-form [name=name]').fill('Изменение с отменой');
  await page.getByRole('button', { name: 'Отмена' }).click();
  await page.reload();
  await page.getByRole('button', { name: 'Редактировать' }).click();
  await page.locator('#field-form [name=name]').fill(`${name} изменено`);
  const marker = page.locator('.leaflet-marker-icon.marker-icon').first();
  const vertex = await marker.boundingBox();
  await page.mouse.move(vertex.x + vertex.width / 2, vertex.y + vertex.height / 2);
  await page.mouse.down();
  await page.mouse.move(vertex.x + vertex.width / 2 + 15, vertex.y + vertex.height / 2 + 10, { steps: 5 });
  await page.mouse.up();
  await page.locator('#field-form button[type=submit], #field-form button:not([type])').first().click();
  await page.waitForURL('**/mvc/map?field=*');
  await page.getByRole('heading', { name: `${name} изменено` }).waitFor();
  const changedGeometry = await page.locator('#field-data > div').evaluateAll((elements, fieldName) => elements.find(element => element.dataset.name === `${fieldName} изменено`).dataset.geometry, name);
  if (changedGeometry === originalGeometry) throw new Error('Геометрия поля не изменилась');
  await page.goto(`${base}/mvc/fields?search=${encodeURIComponent(name)}`);
  const row = page.locator('tr').filter({ hasText: name });
  await row.waitFor();
  await row.locator('.row-menu summary').click();
  page.once('dialog', dialog => dialog.accept());
  await row.getByRole('button', { name: 'Удалить' }).click();
  await row.waitFor({ state: 'detached' });

  await page.goto(`${base}/mvc/experiments/edit`);
  await page.locator('[name=name]').fill(name);
  await page.locator('[name=purpose]').fill('Проверка MVC');
  await page.locator('[name=fieldId]').selectOption({ index: 1 });
  await page.locator('[name=varietyId]').selectOption({ index: 1 });
  await page.locator('[name=sowingDate]').fill('2025-05-01');
  await page.locator('[name=sowingArea]').fill('0.01');
  await page.getByRole('button', { name: 'Сохранить' }).click();
  await page.waitForURL(/\/mvc\/experiments\/\d+$/);
  const author = await page.locator('.session strong').textContent();
  if (!(await page.locator('main').innerText()).includes('Автор опыта: ' + author)) throw new Error('Не отображается автор');
  await page.getByRole('button', { name: 'Начать опыт' }).click();
  await page.getByText('Добавить наблюдение', { exact: true }).click();
  const observation = page.locator('form[action$="/observations/save"]').first();
  await observation.locator('[name=observationDate]').fill('2025-06-01');
  await observation.locator('[name=plantHeight]').fill('20');
  await observation.locator('[name=soilMoisture]').fill('50');
  await observation.getByRole('button', { name: 'Сохранить' }).click();
  await page.getByText('Изменить наблюдение от 01.06.2025').click();
  const observationEdit = page.locator('form[action$="/observations/save"]').last();
  await observationEdit.locator('[name=plantHeight]').fill('25');
  await observationEdit.getByRole('button', { name: 'Сохранить' }).click();
  await page.getByRole('cell', { name: /^25([.,]0+)?$/ }).waitFor();
  await page.locator('svg.growth-chart').first().waitFor();
  await page.getByText('Завершить опыт', { exact: true }).click();
  const complete = page.locator('form[action$="/complete"]');
  await complete.locator('[name=endDate]').fill('2025-09-01');
  await complete.locator('[name=harvestedArea]').fill('0.01');
  await complete.locator('[name=harvestWeight]').fill('28');
  await complete.getByRole('button', { name: 'Завершить' }).click();
  await page.getByText(/Урожайность: 28[.,]00/).waitFor();
  await page.goto(`${base}/mvc/analytics?year=2025`);
  await page.getByRole('link', { name, exact: true }).waitFor();
  await page.getByRole('link', { name, exact: true }).click();
  page.once('dialog', dialog => dialog.accept());
  await page.getByRole('button', { name: 'Удалить', exact: true }).click();
  await page.waitForURL('**/mvc/experiments');
  await page.locator('form[action="/mvc/logout"] button').click();
  await page.waitForURL('**/mvc/login');
  if (errors.length) throw new Error(`Ошибки JavaScript: ${errors.join('; ')}`);
  console.log('MVC: вход, страницы, культура, карта, опыт, наблюдение, урожайность и выход - успешно.');
} finally {
  try {
    const login = await page.request.post(`${base}/api/auth/login`, { data: { email: process.env.AGRO_TEST_USER, password: process.env.AGRO_TEST_PASSWORD } });
    const { token } = await login.json();
    const headers = { Authorization: `Bearer ${token}` };
    for (const [type, matches] of [['experiments', item => item.name === name], ['fields', item => item.name === name || item.name === `${name} изменено`], ['crops', item => item.name === name]]) {
      const response = await page.request.get(`${base}/api/${type}`, { headers });
      for (const item of (await response.json()).filter(matches)) await page.request.delete(`${base}/api/${type}/${item.id}`, { headers });
    }
  } catch (error) {
    console.error(`Не удалось очистить тестовые записи ${name}: ${error.message}`);
  }
  await browser.close();
}

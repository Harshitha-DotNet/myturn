import { expect, Page, test } from '@playwright/test';

/** One visit from start to finish, with a patient's phone, the waiting room screen, reception and a doctor. */

async function login(page: Page, who: string) {
  await page.goto('/login');
  await page.getByRole('button', { name: who }).click();
  await page.getByRole('button', { name: 'Log in' }).click();
  await expect(page.getByText('waiting,')).toBeVisible();
}

test('a patient joins, waits, misses the turn, comes back and is seen', async ({ browser }) => {
  const desk = await (await browser.newContext()).newPage();
  await login(desk, 'Asha, reception');
  await desk.getByRole('button', { name: /Dr. Meera Rao/ }).click();
  await expect(desk.locator('.room')).toContainText(/room 2/i); // until then, the links are still the other doctor's
  const joinLink = await desk.getByRole('link', { name: 'Open the patient page' }).getAttribute('href');
  const screenLink = await desk.getByRole('link', { name: 'Open the waiting room screen' }).getAttribute('href');

  const doctor = await (await browser.newContext()).newPage();
  await login(doctor, 'Dr. Meera Rao');
  await expect(doctor.getByRole('button', { name: /Dr. Arjun Das/ })).toHaveCount(0);

  const phoneContext = await browser.newContext({ viewport: { width: 390, height: 844 } });
  const phone = await phoneContext.newPage();
  await phone.goto(joinLink!);
  await phone.getByLabel('Your name').fill('Test Patient');
  await phone.getByRole('button', { name: 'Get my number' }).click();
  await expect(phone.getByRole('heading', { name: /people before you/ })).toBeVisible();
  const number = Number(await phone.locator('.ticket > .number').textContent());

  // Scanning the same code again shows the same number.
  await phone.goto(joinLink!);
  await expect(phone.locator('.ticket > .number')).toHaveText(`${number}`);

  // A question in other words than the note uses.
  await phone.getByLabel('Your question').fill('Is there a chemist here?');
  await phone.getByRole('button', { name: 'Ask', exact: true }).click();
  await expect(phone.getByText('The pharmacy is next to the main entrance.')).toBeVisible();

  // Reception announces a delay, and the phone shows it without a reload.
  await desk.getByLabel('Reason patients will see').fill('Emergency in the ward');
  await desk.getByRole('button', { name: '20 minutes' }).click();
  await expect(phone.getByText('Emergency in the ward')).toBeVisible();

  // Urgent: with a reason, to the front.
  const row = desk.locator('li', { hasText: 'Test Patient' });
  await row.getByRole('button', { name: 'Urgent' }).click();
  await desk.getByLabel(/go first/).fill('Strong pain');
  await desk.getByRole('button', { name: 'Move to the front' }).click();
  await expect(phone.getByRole('heading', { name: 'You are next' })).toBeVisible();
  await expect(phone.getByText('Please come back now')).toBeVisible();

  // The phone goes offline, is called, and is right again when the signal returns.
  await phoneContext.setOffline(true);
  // The doctor finishes, reception sees it without a reload, and reception calls.
  await expect(desk.getByRole('button', { name: /^Call/ })).toHaveCount(0);
  await expect(doctor.getByRole('button', { name: /^Call/ })).toHaveCount(0);
  await doctor.getByRole('button', { name: 'Finished' }).click();
  await expect(desk.getByText('Room 2 is free')).toBeVisible();
  await desk.getByRole('button', { name: `Call ${number}`, exact: true }).click();
  await phoneContext.setOffline(false);
  await expect(phone.getByRole('heading', { name: /It's your turn. Go to room 2/ })).toBeVisible({ timeout: 40_000 });

  const screen = await (await browser.newContext()).newPage();
  await screen.goto(screenLink!);
  await expect(screen.locator('.now .number')).toHaveText(`${number}`);
  await expect(screen.getByText('Test Patient')).toHaveCount(0);

  // They did not come, then they did.
  await desk.getByRole('button', { name: 'Did not come' }).click();
  await expect(phone.getByRole('heading', { name: 'You missed your turn' })).toBeVisible();
  await phone.getByRole('button', { name: "I'm here" }).click();
  await expect(phone.getByRole('heading', { name: '2 people before you' })).toBeVisible();

  for (let i = 0; i < 3; i++) {
    await desk.getByRole('button', { name: /^Call \d+/ }).click();
    if (i < 2) await doctor.getByRole('button', { name: 'Finished' }).click();
  }
  await expect(phone.getByRole('heading', { name: /It's your turn/ })).toBeVisible();
  await doctor.getByRole('button', { name: 'Finished' }).click();
  await expect(phone.getByRole('heading', { name: "You've been seen" })).toBeVisible();
});

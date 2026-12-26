import { expect, test, type Page } from '@playwright/test'
import { randomUUID } from 'node:crypto'
import { readFile } from 'node:fs/promises'

async function capture(page: Page, name: string) {
  await page.evaluate(() => document.fonts.ready)
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true)
  await page.screenshot({ path: test.info().outputPath(name + '.png'), fullPage: true })
}

test('cadastro, envio, processamento, downloads e acesso ao histórico após novo login', async ({ page }) => {
  const email = 'teste-' + randomUUID().slice(0, 8) + '@example.com'
  const password = randomUUID()
  const credentials = async () => {
    await page.getByLabel('E-mail').fill(email)
    await page.getByLabel('Senha', { exact: true }).fill(password)
  }

  await page.goto('/historico')
  await expect(page).toHaveURL(/\/entrar$/)
  await capture(page, 'login')
  await page.getByRole('link', { name: 'Criar conta' }).click()
  await capture(page, 'cadastro')
  await credentials()
  await page.getByRole('button', { name: 'Criar conta' }).click()
  await expect(page).toHaveURL(/\/enviar$/)
  await capture(page, 'envio')

  await page.getByRole('link', { name: 'Histórico' }).click()
  await expect(page.getByText('Seu histórico está vazio')).toBeVisible()
  await page.getByRole('navigation').getByText('Enviar vídeo').click()
  const input = page.getByLabel('Arquivo de vídeo')
  await expect(input).not.toHaveAttribute('multiple')
  await input.setInputFiles({ name: 'arquivo.txt', mimeType: 'text/plain', buffer: Buffer.from('texto') })
  await expect(page.getByRole('alert')).toContainText('Formato não aceito')
  await input.setInputFiles('tests/amostra.mp4')
  await page.getByRole('button', { name: 'Enviar vídeo' }).click()
  await expect(page).toHaveURL(/\/historico$/)
  await expect(page.getByText('Concluído', { exact: true }).filter({ visible: true })).toBeVisible({ timeout: 35_000 })

  const download = async (name: string, file: string) => {
    const pending = page.waitForEvent('download')
    await page.getByRole('button', { name }).click()
    const result = await pending
    expect(result.suggestedFilename()).toBe(file)
    return readFile(await result.path())
  }
  expect(await download('Baixar original', 'amostra.mp4')).toEqual(await readFile('tests/amostra.mp4'))
  const archive = await download('Baixar ZIP', 'amostra.zip')
  expect(archive.subarray(0, 2).toString()).toBe('PK')
  expect(archive.includes('frame_0001.png')).toBe(true)
  await page.getByRole('searchbox').fill('ausente')
  await expect(page.getByText('Nenhum vídeo encontrado')).toBeVisible()
  await page.getByText('Limpar filtros').click()
  await page.getByRole('button', { name: 'Sair da conta' }).click()
  await expect(page).toHaveURL(/\/entrar$/)
  await credentials()
  await page.getByRole('button', { name: 'Entrar', exact: true }).click()
  await expect(page).toHaveURL(/\/enviar$/)
  await input.setInputFiles({ name: 'invalido.mp4', mimeType: 'video/mp4', buffer: Buffer.from('inválido') })
  await page.getByRole('button', { name: 'Enviar vídeo' }).click()
  await expect(page.getByText('Falhou', { exact: true }).filter({ visible: true })).toBeVisible({ timeout: 20_000 })
  await page.reload()
  await expect(page.getByRole('listitem')).toHaveCount(2)
  await expect(page.getByText('Vídeo enviado para processamento.')).toHaveCount(0)
  await capture(page, 'historico')
  await page.getByRole('combobox').selectOption('Failed')
  await expect(page.getByRole('listitem')).toHaveCount(1)
  await expect(page.getByRole('button', { name: /Baixar ZIP/ })).toHaveCount(0)
})

test('recusa credenciais inválidas e permite conferir a senha', async ({ page }) => {
  await page.goto('/entrar')
  await page.getByLabel('E-mail').fill(randomUUID() + '@example.com')
  const password = page.getByLabel('Senha', { exact: true })
  await password.fill(randomUUID())
  await page.getByRole('button', { name: 'Mostrar senha' }).click()
  await expect(password).toHaveAttribute('type', 'text')
  await page.getByRole('button', { name: 'Ocultar senha' }).click()
  await expect(password).toHaveAttribute('type', 'password')
  await page.getByRole('button', { name: 'Entrar', exact: true }).click()
  await expect(page.getByRole('alert')).toContainText('E-mail ou senha incorretos')
  await expect(page).toHaveURL(/\/entrar$/)
})

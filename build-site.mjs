import { copyFileSync, mkdirSync, readFileSync } from 'node:fs'
import { strict as assert } from 'node:assert'

const page = readFileSync('website.html', 'utf8')
const policy = readFileSync('PRIVACY.md', 'utf8')
const section = page.split('id="privacy">')[1]?.split('</details>')[0]
assert.ok(section, 'Missing privacy disclosure')
const normalize = s => s.replace(/\s+/g, ' ').trim()
assert.equal(normalize(section.replace(/<[^>]+>/g, '')),
  normalize(policy.replace(/^#+ /gm, '').replace(/\[([^\]]+)\]\([^)]+\)/g, '$1')),
  'Update website.html and PRIVACY.md together')
for (const [, url] of policy.matchAll(/\]\((https:[^)]+)\)/g)) {
  assert.ok(section.includes('href="' + url + '"'), 'Missing privacy link ' + url)
}
assert.equal(page.split('href="./LockTFIn-Setup.exe"').length - 1, 3)

mkdirSync('dist', { recursive: true })
copyFileSync('website.html', 'dist/index.html')
for (const file of ['LockTFIn.png', 'LockTFIn.ico', 'LockTFIn-Setup.exe']) {
  copyFileSync(file, 'dist/' + file)
}

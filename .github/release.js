// Everything about a release that isn't building it:
//   node .github/release.js version 1.2.0          writes the number in the code
//   node .github/release.js check v1.2.0           is it the number in the code, with its news?
//   node .github/release.js files v1.2.0 <folder>  latest.json, SHA256SUMS.txt and notes.md for the setup in there
const fs = require('fs'), path = require('path'), crypto = require('crypto');
const root = path.join(__dirname, '..'), read = f => fs.readFileSync(path.join(root, f), 'utf8').replace(/^\uFEFF/, '');
const [what, tag = '', folder] = process.argv.slice(2), version = tag.replace(/^v/, '');
const stop = text => { console.error(text); process.exit(1); };
if (!/^\d+\.\d+\.\d+$/.test(version)) stop('which version? such as 1.2.0');
const code = 'src/Ui/App.cs', where = /AssemblyVersion\("([\d.]+)\.0"\)/;
const setup = 'Flix-RestAura-Setup.exe', news = JSON.parse(read('src/Core/news.json'))[version];

if (what === 'version') {
  const whole = fs.readFileSync(path.join(root, code), 'utf8');
  fs.writeFileSync(path.join(root, code), whole.replace(where, `AssemblyVersion("${version}.0")`));
  console.log(`${version} is in the code.` + (news ? '' : ' Now its news: src/Core/news.json.'));
} else if (what === 'check') {
  const found = read(code).match(where)?.[1];
  if (found !== version) stop(`${code} says ${found}, not ${version}`);
  if (!news?.en?.length || !news.ar?.length) stop(`src/Core/news.json says nothing about ${version}`);
  console.log(`${version}: fine`);
} else if (what === 'files') {
  const file = fs.readFileSync(path.join(folder, setup)), sha256 = crypto.createHash('sha256').update(file).digest('hex');
  const put = (name, text) => fs.writeFileSync(path.join(folder, name), text);
  // What an installed RestAura reads (src/Work/Updates.cs).
  put('latest.json', JSON.stringify({ version, size: file.length, sha256 }) + '\n');
  put('SHA256SUMS.txt', `${sha256}  ${setup}\n`);
  const list = entries => entries.map(([, title, text]) => `- **${title}**: ${text}`).join('\n');
  put('notes.md', `${list(news.en)}

<div dir="rtl">

${list(news.ar)}

</div>

---

**${setup}** is all you need. Inside an installed RestAura the update shows up by itself, and your settings stay as they are.

SHA-256: \`${sha256}\`
Built on GitHub from this tag. To check: \`gh attestation verify ${setup} -R ${process.env.GITHUB_REPOSITORY || 'Sattout-Flix/Flix-RestAura'}\`
`);
  console.log(`${setup}: ${file.length} bytes, ${sha256}`);
} else stop('version, check or files');

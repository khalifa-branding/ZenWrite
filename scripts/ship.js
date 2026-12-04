#!/usr/bin/env node
/**
 * ZenWrite Unified Git + Deploy CLI (`ship`)
 *
 * Automates: pre-flight checks -> `git add .` -> secret guard -> diff-based
 * commit message generation -> `git commit` -> `git push` -> deployment trigger
 * & verification. Fails fast on any step error without running subsequent steps.
 */

const { execFileSync, spawnSync } = require('child_process');
const fs = require('fs');
const path = require('path');
const readline = require('readline');

function printHelp() {
    console.log(`
ZenWrite Unified Git & Deploy CLI

Usage:
  node scripts/ship.js [options]
  npm run ship [-- options]
  npm run ship:auto

Options:
  -y, --yes               Skip interactive confirmation prompt
  -m, --message <text>    Use an explicit commit message instead of auto-generating
      --deploy-cmd <cmd>  Run a custom deployment command after push (overrides GitHub Pages)
      --deploy-only       Skip staging/commit/push and run the deployment step directly
      --dry-run           Preview files, generated commit message, and deploy target without mutating git
  -h, --help              Show this help message

Environment Variables:
  DEPLOY_CMD              Optional custom deploy command (used if --deploy-cmd is omitted)
  GEMINI_API_KEY          Optional Gemini API key for AI-refined commit messages (offline fallback built-in)
`.trim());
}

function parseArgs(argv) {
    const opts = {
        yes: false,
        dryRun: false,
        deployOnly: false,
        message: '',
        deployCmd: process.env.DEPLOY_CMD || '',
        help: false
    };

    for (let i = 0; i < argv.length; i++) {
        const arg = argv[i];
        if (arg === '-h' || arg === '--help') {
            opts.help = true;
        } else if (arg === '-y' || arg === '--yes') {
            opts.yes = true;
        } else if (arg === '--dry-run') {
            opts.dryRun = true;
        } else if (arg === '--deploy-only') {
            opts.deployOnly = true;
        } else if (arg === '-m' || arg === '--message') {
            if (i + 1 >= argv.length) {
                abortStep('Argument Parsing', `Flag "${arg}" requires a commit message value.`);
            }
            opts.message = argv[++i].trim();
        } else if (arg.startsWith('--message=')) {
            opts.message = arg.slice('--message='.length).trim();
        } else if (arg === '--deploy-cmd') {
            if (i + 1 >= argv.length) {
                abortStep('Argument Parsing', 'Flag "--deploy-cmd" requires a command string.');
            }
            opts.deployCmd = argv[++i].trim();
        } else if (arg.startsWith('--deploy-cmd=')) {
            opts.deployCmd = arg.slice('--deploy-cmd='.length).trim();
        } else {
            abortStep('Argument Parsing', `Unknown option "${arg}". Run with --help for usage.`);
        }
    }
    return opts;
}

function abortStep(stepName, reason, details = '') {
    console.error(`\n[ABORTED] Step "${stepName}" failed: ${reason}`);
    if (details && details.trim()) {
        console.error(details.trim());
    }
    process.exit(1);
}

function runCmd(bin, args, stepName, { allowFailure = false, inheritStdio = false, trim = true } = {}) {
    try {
        const output = execFileSync(bin, args, {
            encoding: 'utf8',
            stdio: inheritStdio ? 'inherit' : ['ignore', 'pipe', 'pipe']
        });
        const text = output || '';
        return { ok: true, stdout: trim ? text.trim() : text.replace(/[\r\n]+$/, ''), stderr: '' };
    } catch (err) {
        const stdout = err.stdout ? String(err.stdout).trim() : '';
        const stderr = err.stderr ? String(err.stderr).trim() : '';
        const combined = [stderr, stdout].filter(Boolean).join('\n') || err.message;
        if (allowFailure) {
            return { ok: false, status: err.status ?? 1, stdout, stderr, error: combined };
        }
        abortStep(stepName, `${bin} ${args.join(' ')} exited with code ${err.status ?? 1}`, combined);
    }
}

function runShell(cmd, stepName) {
    const res = spawnSync(cmd, {
        shell: true,
        stdio: 'inherit',
        encoding: 'utf8'
    });
    if (res.error) {
        abortStep(stepName, res.error.message);
    }
    if (res.status !== 0) {
        abortStep(stepName, `Deploy command exited with code ${res.status}`);
    }
}

function isSensitiveFilename(filePath) {
    const base = path.basename(filePath).toLowerCase();
    if (base === '.env' || (base.startsWith('.env.') && base !== '.env.example')) return true;
    if (base.endsWith('.pem') || base.endsWith('.key') || base.endsWith('.p12')) return true;
    if (base.includes('api key') || base.includes('apikey') || base.includes('secret')) {
        if (base.endsWith('.txt') || base.endsWith('.json')) return true;
    }
    return false;
}

function parsePorcelainStatus(porcelainOutput) {
    const entries = [];
    for (const line of porcelainOutput.split(/\r?\n/)) {
        if (!line.trim()) continue;
        const code = line.slice(0, 2);
        let file = line.slice(3).trim();
        if (file.includes(' -> ')) {
            file = file.split(' -> ').pop().trim();
        }
        file = file.replace(/^"|"$/g, '');
        let kind = 'M';
        if (code.includes('?') || code.includes('A')) kind = 'A';
        else if (code.includes('D')) kind = 'D';
        else if (code.includes('R')) kind = 'R';
        entries.push({ status: kind, file });
    }
    return entries;
}

function parseNameStatus(output) {
    const entries = [];
    for (const line of output.split(/\r?\n/)) {
        if (!line.trim()) continue;
        const parts = line.split('\t');
        const status = (parts[0] || 'M')[0];
        const file = parts[parts.length - 1];
        entries.push({ status, file });
    }
    return entries;
}

function inferScope(files) {
    const scopes = new Set();
    for (const f of files) {
        const norm = f.replace(/\\/g, '/').toLowerCase();
        if (norm.startsWith('desktop-assistant/')) scopes.add('desktop');
        else if (norm.startsWith('chrome-extension/')) scopes.add('extension');
        else if (norm.startsWith('scripts/')) scopes.add('scripts');
        else if (norm === 'sw.js' || norm === 'web-editor/sw.js' || norm === 'manifest.json') scopes.add('pwa');
        else if (norm === 'index.html' || norm === 'web-editor/editor.html') scopes.add('web');
        else if (norm === 'server.js' || norm === 'package.json' || norm === 'railway.json' || norm === 'procfile') scopes.add('config');
        else if (norm.endsWith('.md')) scopes.add('docs');
    }
    if (scopes.size === 0) return 'repo';
    if (scopes.size === 1) return [...scopes][0];
    if (scopes.size === 2 && scopes.has('web') && scopes.has('pwa')) return 'web';
    if (scopes.has('scripts') && scopes.has('config') && scopes.size === 2) return 'scripts';
    return [...scopes].slice(0, 2).join(',');
}

function generateDeterministicCommitMessage(entries, numstatOutput) {
    const files = entries.map(e => e.file);
    const scope = inferScope(files);
    const allDocs = entries.length > 0 && entries.every(e => e.file.toLowerCase().endsWith('.md'));
    const allConfig = entries.length > 0 && entries.every(e =>
        ['package.json', 'sw.js', 'web-editor/sw.js', 'railway.json', 'manifest.json', 'procfile', 'config.js']
            .includes(e.file.replace(/\\/g, '/').toLowerCase())
    );
    const hasAdds = entries.some(e => e.status === 'A');
    const allDeletes = entries.length > 0 && entries.every(e => e.status === 'D');

    let insertions = 0;
    let deletions = 0;
    for (const line of numstatOutput.split(/\r?\n/)) {
        const m = line.match(/^(\d+)\t(\d+)\t/);
        if (m) {
            insertions += Number(m[1]);
            deletions += Number(m[2]);
        }
    }

    let type = 'chore';
    if (allDocs) type = 'docs';
    else if (allConfig) type = 'chore';
    else if (hasAdds) type = 'feat';
    else if (allDeletes) type = 'refactor';
    else if (deletions > 0 && insertions > 0 && Math.abs(insertions - deletions) < Math.max(insertions, deletions) * 0.25 && entries.length <= 3) {
        type = 'refactor';
    } else if (files.some(f => f.endsWith('.html') || f.endsWith('.js') || f.endsWith('.cs'))) {
        type = insertions >= deletions ? 'feat' : 'fix';
    }

    const shortNames = [...new Set(files.map(f => path.basename(f)))].slice(0, 3);
    const extraCount = files.length - shortNames.length;

    let actionVerb = 'update';
    if (hasAdds && entries.every(e => e.status === 'A')) actionVerb = 'add';
    else if (allDeletes) actionVerb = 'remove';
    else if (type === 'docs') actionVerb = 'update';

    let subjectDetail = shortNames.join(', ');
    if (extraCount > 0) {
        subjectDetail += ` (+${extraCount} more)`;
    }

    const header = `${type}(${scope}): ${actionVerb} ${subjectDetail}`;
    return header.length <= 72 ? header : `${header.slice(0, 69)}...`;
}

async function maybeGenerateGeminiCommitMessage(entries, diffSummary, fallbackMsg) {
    const apiKey = (process.env.GEMINI_API_KEY || '').trim();
    if (!apiKey) return fallbackMsg;

    const controller = new AbortController();
    const timer = setTimeout(() => controller.abort(), 8000);
    try {
        const fileList = entries.slice(0, 20).map(e => `${e.status} ${e.file}`).join('\n');
        const prompt = [
            'Generate a single-line Conventional Commit message (max 72 chars) for these staged git changes.',
            'Format: <type>(<scope>): <imperative summary>',
            'Return ONLY the single-line commit message with no quotes or backticks.',
            '',
            'Files:',
            fileList,
            '',
            'Diff stat:',
            diffSummary.slice(0, 2500)
        ].join('\n');

        const resp = await fetch('https://generativelanguage.googleapis.com/v1beta/models/gemini-3.5-flash-lite:generateContent', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
                'x-goog-api-key': apiKey
            },
            body: JSON.stringify({
                contents: [{ parts: [{ text: prompt }] }],
                generationConfig: { temperature: 0.2, maxOutputTokens: 64 }
            }),
            signal: controller.signal
        });
        if (!resp.ok) return fallbackMsg;
        const data = await resp.json();
        const text = (data.candidates?.[0]?.content?.parts || [])
            .filter(p => !p.thought && typeof p.text === 'string')
            .map(p => p.text)
            .join('')
            .trim()
            .split(/\r?\n/)[0]
            .replace(/^["'`]|["'`]$/g, '')
            .trim();
        if (text && text.length >= 8 && text.length <= 72) {
            return text;
        }
    } catch (_) {
        // Silent fallback to deterministic generator
    } finally {
        clearTimeout(timer);
    }
    return fallbackMsg;
}

function askQuestion(promptText) {
    const rl = readline.createInterface({ input: process.stdin, output: process.stdout });
    return new Promise(resolve => {
        rl.question(promptText, answer => {
            rl.close();
            resolve(answer.trim());
        });
    });
}

function parseGitHubRepoFromRemote(remoteUrl) {
    const m = remoteUrl.match(/github\.com[:/]([^/]+)\/([^/.]+?)(?:\.git)?$/i);
    if (!m) return null;
    return { owner: m[1], repo: m[2] };
}

function sleep(ms) {
    return new Promise(resolve => setTimeout(resolve, ms));
}

async function verifyHttpOk(url) {
    const controller = new AbortController();
    const timer = setTimeout(() => controller.abort(), 10000);
    try {
        const resp = await fetch(url, { method: 'GET', redirect: 'follow', signal: controller.signal });
        return { ok: resp.ok, status: resp.status };
    } catch (err) {
        return { ok: false, status: err.message };
    } finally {
        clearTimeout(timer);
    }
}

async function deployViaGitHubPages(headSha) {
    console.log('\n[5/5] Triggering & verifying GitHub Pages deployment...');

    const remoteUrlRes = runCmd('git', ['remote', 'get-url', 'origin'], 'Deploy Pre-flight');
    const ghRepo = parseGitHubRepoFromRemote(remoteUrlRes.stdout);
    if (!ghRepo) {
        abortStep('Deploy', `Remote "origin" (${remoteUrlRes.stdout}) is not a GitHub repository. Pass --deploy-cmd "<cmd>" instead.`);
    }

    const ghCheck = runCmd('gh', ['auth', 'status'], 'Deploy Auth', { allowFailure: true });
    if (!ghCheck.ok) {
        abortStep('Deploy Auth', 'GitHub CLI (`gh`) is unavailable or not authenticated. Run `gh auth login` or pass --deploy-cmd.', ghCheck.error);
    }

    const repoSlug = `${ghRepo.owner}/${ghRepo.repo}`;
    const triggerRes = runCmd('gh', ['api', '-X', 'POST', `repos/${repoSlug}/pages/builds`], 'Deploy Trigger', { allowFailure: true });
    if (!triggerRes.ok && !/409|already/i.test(triggerRes.error)) {
        abortStep('Deploy Trigger', `Could not trigger GitHub Pages build for ${repoSlug}`, triggerRes.error);
    }
    console.log(` -> Pages build queued for ${repoSlug} (commit ${headSha.slice(0, 7)})`);

    const maxWaitMs = 120_000;
    const pollIntervalMs = 4000;
    const deadline = Date.now() + maxWaitMs;
    let latestBuild = null;

    while (Date.now() < deadline) {
        const pollRes = runCmd('gh', ['api', `repos/${repoSlug}/pages/builds/latest`], 'Deploy Poll');
        try {
            latestBuild = JSON.parse(pollRes.stdout);
        } catch (err) {
            abortStep('Deploy Poll', 'Failed to parse GitHub Pages build status JSON', pollRes.stdout);
        }

        const matchesCommit = !headSha || latestBuild.commit === headSha;
        if (matchesCommit && latestBuild.status === 'built') {
            console.log(` -> GitHub Pages build succeeded (${latestBuild.commit.slice(0, 7)})`);
            break;
        }
        if (matchesCommit && latestBuild.status === 'errored') {
            abortStep('Deploy Build', `GitHub Pages build errored: ${latestBuild.error?.message || 'unknown error'}`);
        }
        process.stdout.write(` -> Waiting for Pages build (status: ${latestBuild.status}, commit: ${(latestBuild.commit || '').slice(0, 7)})...\n`);
        await sleep(pollIntervalMs);
    }

    if (!latestBuild || (headSha && latestBuild.commit !== headSha) || latestBuild.status !== 'built') {
        abortStep('Deploy Timeout', `Timed out after ${maxWaitMs / 1000}s waiting for commit ${headSha.slice(0, 7)} to finish building.`);
    }

    let liveUrl = `https://${ghRepo.owner}.github.io/${ghRepo.repo}/`;
    const pagesMeta = runCmd('gh', ['api', `repos/${repoSlug}/pages`], 'Deploy URL Lookup', { allowFailure: true });
    if (pagesMeta.ok) {
        try {
            const parsed = JSON.parse(pagesMeta.stdout);
            if (parsed.html_url) liveUrl = parsed.html_url;
        } catch (_) {}
    }

    const health = await verifyHttpOk(liveUrl);
    if (!health.ok) {
        abortStep('Deploy Healthcheck', `Live URL ${liveUrl} returned non-OK status: ${health.status}`);
    }
    console.log(` -> Live site verified: ${liveUrl} (HTTP ${health.status})`);
}

async function main() {
    const opts = parseArgs(process.argv.slice(2));
    if (opts.help) {
        printHelp();
        return;
    }

    // 1. Pre-flight repository checks
    console.log('[1/5] Checking git repository & branch...');
    const insideWorkTree = runCmd('git', ['rev-parse', '--is-inside-work-tree'], 'Git Pre-flight');
    if (insideWorkTree.stdout !== 'true') {
        abortStep('Git Pre-flight', 'Current directory is not a git work tree.');
    }

    const branch = runCmd('git', ['branch', '--show-current'], 'Git Branch').stdout;
    if (!branch) {
        abortStep('Git Branch', 'Detached HEAD detected. Checkout a named branch before pushing.');
    }

    const upstreamRes = runCmd('git', ['rev-parse', '--abbrev-ref', '--symbolic-full-name', '@{u}'], 'Git Upstream', { allowFailure: true });
    const hasUpstream = upstreamRes.ok && Boolean(upstreamRes.stdout);
    const pushTargetLabel = hasUpstream ? upstreamRes.stdout : `origin/${branch} (new upstream)`;

    if (opts.deployOnly) {
        const headSha = runCmd('git', ['rev-parse', 'HEAD'], 'Git HEAD').stdout;
        if (opts.dryRun) {
            console.log(`[DRY-RUN] Would run deploy-only for ${branch} (${headSha.slice(0, 7)}).`);
            return;
        }
        if (opts.deployCmd) {
            console.log(`\n[5/5] Running custom deploy command: ${opts.deployCmd}`);
            runShell(opts.deployCmd, 'Deploy');
        } else {
            await deployViaGitHubPages(headSha);
        }
        console.log('\nDone.');
        return;
    }

    const rawStatus = runCmd('git', ['status', '--porcelain', '-uall'], 'Git Status', { trim: false }).stdout;
    if (!rawStatus.trim()) {
        console.log(`Working tree is clean on branch "${branch}". Nothing to commit or push.`);
        return;
    }

    // 2. Stage files (`git add .`) and validate safety
    console.log('[2/5] Staging modified and new files...');
    let stagedEntries = [];
    let numstatOut = '';
    let statOut = '';

    if (opts.dryRun) {
        stagedEntries = parsePorcelainStatus(rawStatus);
        numstatOut = runCmd('git', ['diff', '--numstat'], 'Git Diff Numstat', { allowFailure: true }).stdout;
        statOut = runCmd('git', ['diff', '--stat'], 'Git Diff Stat', { allowFailure: true }).stdout;
    } else {
        runCmd('git', ['add', '.'], 'Git Stage');
        const nameStatus = runCmd('git', ['diff', '--cached', '--name-status'], 'Git Staged Inspect').stdout;
        stagedEntries = parseNameStatus(nameStatus);
        numstatOut = runCmd('git', ['diff', '--cached', '--numstat'], 'Git Diff Numstat').stdout;
        statOut = runCmd('git', ['diff', '--cached', '--stat'], 'Git Diff Stat').stdout;
    }

    if (stagedEntries.length === 0) {
        console.log('No staged changes detected after `git add .`. Exiting safely.');
        return;
    }

    const flaggedSecrets = stagedEntries.map(e => e.file).filter(isSensitiveFilename);
    if (flaggedSecrets.length > 0) {
        if (!opts.dryRun) {
            runCmd('git', ['reset'], 'Git Unstage', { allowFailure: true });
        }
        abortStep('Secret Guard', `Blocked potentially sensitive file(s): ${flaggedSecrets.join(', ')}`);
    }

    // 3. Build commit message
    let commitMsg = opts.message;
    if (!commitMsg) {
        const deterministic = generateDeterministicCommitMessage(stagedEntries, numstatOut);
        commitMsg = await maybeGenerateGeminiCommitMessage(stagedEntries, statOut, deterministic);
    }

    console.log(`\nBranch:  ${branch} -> ${pushTargetLabel}`);
    console.log(`Files (${stagedEntries.length}):`);
    stagedEntries.slice(0, 12).forEach(e => console.log(`  ${e.status}  ${e.file}`));
    if (stagedEntries.length > 12) console.log(`  ... and ${stagedEntries.length - 12} more`);
    console.log(`Commit:  ${commitMsg}`);
    console.log(`Deploy:  ${opts.deployCmd ? opts.deployCmd : 'GitHub Pages (trigger + poll + HTTP verify)'}`);

    if (opts.dryRun) {
        console.log('\n[DRY-RUN] No git commit, push, or deployment executed.');
        return;
    }

    if (!opts.yes && process.stdin.isTTY) {
        const ans = await askQuestion('\nProceed with commit, push, and deploy? [Y/e(dit)/n]: ');
        const lower = ans.toLowerCase();
        if (lower === 'n' || lower === 'no') {
            abortStep('Confirmation', 'Aborted by user before commit.');
        }
        if (lower === 'e' || lower === 'edit') {
            const edited = await askQuestion('Enter commit message: ');
            if (!edited) abortStep('Confirmation', 'Commit message cannot be empty.');
            commitMsg = edited;
        }
    }

    // 4. Commit & Push
    console.log('\n[3/5] Committing changes...');
    runCmd('git', ['commit', '-m', commitMsg], 'Git Commit', { inheritStdio: true });
    const headSha = runCmd('git', ['rev-parse', 'HEAD'], 'Git HEAD').stdout;

    console.log(`\n[4/5] Pushing "${branch}" to ${pushTargetLabel}...`);
    if (hasUpstream) {
        runCmd('git', ['push'], 'Git Push', { inheritStdio: true });
    } else {
        runCmd('git', ['push', '-u', 'origin', branch], 'Git Push', { inheritStdio: true });
    }

    // 5. Trigger & verify deploy
    if (opts.deployCmd) {
        console.log(`\n[5/5] Running custom deploy command: ${opts.deployCmd}`);
        runShell(opts.deployCmd, 'Deploy');
    } else {
        await deployViaGitHubPages(headSha);
    }

    console.log(`\n[SUCCESS] Commit ${headSha.slice(0, 7)} committed, pushed, and deployed cleanly.`);
}

main().catch(err => {
    abortStep('Unhandled Error', err && err.message ? err.message : String(err));
});

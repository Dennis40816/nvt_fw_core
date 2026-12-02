# Copyright (c) 2026 Dennis Liu. All rights reserved.
"""Self test for dup_ratchet.py on a throwaway git repository."""
import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
TOOL = ROOT / 'tools/repo-checks/dup_ratchet.py'
CHECKER = ROOT / 'tools/repo-checks/repo-health.ps1'
BODY = ''.join(f'        total += values[{i}] * weights[{i}] + offset;\n' for i in range(8))


def source(name, body=BODY):
    return f'using System;\nnamespace Demo;\n\nclass {name}\n{{\n    int {name}Sum(int[] values, int[] weights, int offset)\n    {{\n        var total = 0;\n{body}        return total;\n    }}\n}}\n'


class Ratchet(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name) / 'repo'
        self.baseline = self.root / 'eng/code-health/dup-baseline.json'
        subprocess.run(['git', 'init', '-q', str(self.root)], check=True)
        self.baseline.parent.mkdir(parents=True)
        self.write('src/First.cs', source('First'))
        self.write('src/Second.cs', source('Second'))
        self.commit()

    def write(self, path, text):
        target = self.root / path
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_text(text, encoding='utf-8')

    def commit(self):
        for args in (['add', '-A'], ['-c', 'user.name=t', '-c', 'user.email=t@example.invalid', '-c', 'commit.gpgsign=false', 'commit', '-q', '-m', 'x']):
            subprocess.run(['git', '-C', str(self.root), *args], check=True, capture_output=True)

    def run_tool(self, *extra):
        return subprocess.run([sys.executable, '-I', '-B', '-X', 'utf8', str(TOOL), '--repo', 'demo', '--root', str(self.root),
                               '--baseline', str(self.baseline), *extra], capture_output=True, text=True, encoding='utf-8')

    def tokens(self):
        return json.loads(self.baseline.read_text(encoding='utf-8'))['repos']['demo']['tokens']

    def test_a_new_copy_fails_and_is_named(self):
        self.assertEqual(0, self.run_tool('--update').returncode)
        before = self.tokens()
        self.assertGreater(before, 0)
        self.assertEqual(0, self.run_tool().returncode)
        self.write('src/Third.cs', source('Third'))  # untracked, not ignored: counted before commit
        result = self.run_tool()
        self.assertEqual(1, result.returncode, result.stdout + result.stderr)
        self.assertIn('src/Third.cs', result.stdout)

    def test_update_never_raises_the_baseline(self):
        self.run_tool('--update')
        before = self.tokens()
        self.write('src/Third.cs', source('Third'))
        self.assertEqual(1, self.run_tool('--update').returncode)
        self.assertEqual(before, self.tokens())

    def test_update_lowers_the_baseline(self):
        self.run_tool('--update')
        (self.root / 'src/Second.cs').unlink()
        self.assertEqual(0, self.run_tool('--update').returncode)
        self.assertEqual(0, self.tokens())

    def test_generated_build_output_and_other_folders_are_not_counted(self):
        self.run_tool('--update')
        for path in ('src/obj/Copy.cs', 'src/bin/Copy.cs', 'src/Copy.g.cs', 'src/Copy.Designer.cs', 'tests/Copy.cs'):
            self.write(path, source('Third'))
        self.assertEqual(0, self.run_tool().returncode)

    def test_a_ref_ignores_the_working_tree(self):
        self.run_tool('--update')
        self.write('src/Third.cs', source('Third'))
        self.assertEqual(0, self.run_tool('--ref', 'HEAD').returncode)
        self.commit()
        self.assertEqual(1, self.run_tool('--ref', 'HEAD').returncode)

    def test_cannot_compare_is_not_a_pass(self):
        self.assertEqual(2, self.run_tool().returncode)  # no baseline
        self.run_tool('--update')
        data = json.loads(self.baseline.read_text(encoding='utf-8'))
        data['config']['minimum_tokens'] = 500
        self.baseline.write_text(json.dumps(data), encoding='utf-8')
        self.assertEqual(2, self.run_tool().returncode)
        data['config']['minimum_tokens'] = 75
        data['repos']['demo']['tokens'] = float('nan')
        self.baseline.write_text(json.dumps(data), encoding='utf-8')
        self.assertEqual(2, self.run_tool().returncode)
        self.baseline.unlink()
        self.run_tool('--update')
        self.assertEqual(0, self.run_tool().returncode)
        self.assertEqual(2, self.run_tool('--ref', 'no-such-ref').returncode)

    def test_back_to_back_copies_in_one_file_count(self):
        self.write('src/Second.cs', 'class Empty { }\n')
        self.write('src/First.cs', source('First', BODY * 3))
        self.run_tool('--update')
        before = self.tokens()
        self.write('src/First.cs', source('First', BODY * 4))
        result = self.run_tool()
        self.assertEqual(1, result.returncode, result.stdout + result.stderr)
        self.assertIn('ABOVE', result.stdout)
        self.assertGreater(before, 0)

    def test_reduction_requires_lowering_in_the_same_change(self):
        self.run_tool('--update')
        before = self.baseline.read_bytes()
        (self.root / 'src/Second.cs').unlink()
        result = self.run_tool()
        self.assertEqual(1, result.returncode, result.stdout + result.stderr)
        self.assertIn('BELOW', result.stdout)
        self.assertIn('repo-health.ps1 -Mode LowerBaseline', result.stdout)
        self.assertIn('eng/code-health/dup-baseline.json', result.stdout)
        self.assertEqual(before, self.baseline.read_bytes())

    def test_first_introduction_passes_against_a_base_without_the_baseline(self):
        self.run_tool('--update')
        result = self.run_tool('--base-ref', 'HEAD')
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)

    def test_base_ref_rejects_a_raised_baseline_including_update(self):
        self.run_tool('--update')
        self.commit()
        stored = json.loads(self.baseline.read_bytes())
        stored['repos']['demo']['tokens'] += 1
        self.baseline.write_text(json.dumps(stored), encoding='utf-8')
        before = self.baseline.read_bytes()
        for extra in ((), ('--update',)):
            with self.subTest(extra=extra):
                result = self.run_tool('--base-ref', 'HEAD', *extra)
                self.assertEqual(1, result.returncode, result.stdout + result.stderr)
                self.assertIn('exceeds base baseline', result.stdout)
                self.assertEqual(before, self.baseline.read_bytes())

    def test_update_cannot_reset_an_existing_repository_baseline(self):
        self.run_tool('--update')
        self.commit()
        stored = json.loads(self.baseline.read_bytes())
        stored['repos'].clear()
        self.baseline.write_text(json.dumps(stored), encoding='utf-8')
        before = self.baseline.read_bytes()
        result = self.run_tool('--base-ref', 'HEAD', '--update')
        self.assertEqual(2, result.returncode, result.stdout + result.stderr)
        self.assertEqual(before, self.baseline.read_bytes())

    def test_a_lower_baseline_passes_against_the_base(self):
        self.run_tool('--update')
        self.commit()
        (self.root / 'src/Second.cs').unlink()
        result = self.run_tool('--base-ref', 'HEAD', '--update')
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertEqual(0, self.tokens())
        result = self.run_tool('--base-ref', 'HEAD')
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)

    def run_health_step(self, *, update=False, base='HEAD'):
        self.write('eng/core-health.lock.json', (ROOT / 'eng/core-health.lock.json').read_text(encoding='utf-8'))
        checker = CHECKER.as_posix().replace("'", "''")
        root = self.root.as_posix().replace("'", "''")
        command = f". '{checker}' -FunctionsOnly; $Root = '{root}'; $Repo = 'demo'; $script:AllowedCommit = '{base}'; exit (Invoke-DupRatchet" + (' -Update' if update else '') + ')'
        return subprocess.run(['pwsh', '-NoProfile', '-NonInteractive', '-Command', command],
                              capture_output=True, text=True, encoding='utf-8', timeout=30)

    def test_health_step_skips_a_repository_without_the_baseline(self):
        result = self.run_health_step()
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertEqual('', result.stdout)
        self.assertFalse(self.baseline.exists())

    def test_health_step_passes_exact_debt_and_first_introduction(self):
        self.run_tool('--update')
        result = self.run_health_step()
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertIn('duplicated tokens', result.stdout)

    def test_health_step_growth_lists_files_and_lines_and_update_never_raises(self):
        self.run_tool('--update')
        before = self.baseline.read_bytes()
        self.write('src/Third.cs', source('Third'))
        for update in (False, True):
            with self.subTest(update=update):
                result = self.run_health_step(update=update)
                self.assertEqual(1, result.returncode, result.stdout + result.stderr)
                self.assertIn('src/Third.cs (lines ', result.stdout)
                self.assertEqual(before, self.baseline.read_bytes())

    def test_health_step_reduction_fails_then_lowering_passes(self):
        self.run_tool('--update')
        self.commit()
        (self.root / 'src/Second.cs').unlink()
        result = self.run_health_step()
        self.assertEqual(1, result.returncode, result.stdout + result.stderr)
        self.assertIn('run repo-health.ps1 -Mode LowerBaseline', result.stdout)
        result = self.run_health_step(update=True)
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertEqual(0, self.tokens())
        result = self.run_health_step()
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)

    def test_health_step_cannot_raise_the_baseline_at_the_base_ref(self):
        self.run_tool('--update')
        self.commit()
        stored = json.loads(self.baseline.read_bytes())
        stored['repos']['demo']['tokens'] += 1
        self.baseline.write_text(json.dumps(stored), encoding='utf-8')
        result = self.run_health_step()
        self.assertEqual(1, result.returncode, result.stdout + result.stderr)
        self.assertIn('exceeds base baseline', result.stdout)

    def test_health_step_a_baseline_at_the_base_ref_cannot_be_removed(self):
        self.run_tool('--update')
        self.commit()
        self.baseline.unlink()
        result = self.run_health_step()
        self.assertEqual(1, result.returncode, result.stdout + result.stderr)
        self.assertIn('was removed', result.stdout)

    def test_health_step_tool_error_is_not_a_pass(self):
        self.run_tool('--update')
        stored = json.loads(self.baseline.read_bytes())
        stored['config']['minimum_tokens'] = 500
        self.baseline.write_text(json.dumps(stored), encoding='utf-8')
        result = self.run_health_step()
        self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertIn('Duplicate-code ratchet exited 2', result.stderr)


if __name__ == '__main__':
    unittest.main()

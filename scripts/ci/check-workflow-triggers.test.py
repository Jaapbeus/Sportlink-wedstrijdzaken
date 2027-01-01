#!/usr/bin/env python3
"""Zelftest van check-workflow-triggers.py (#2097): de guard kan rood worden, en alleen terecht."""
import pathlib
import subprocess
import sys
import tempfile
import unittest

GUARD = pathlib.Path(__file__).with_name("check-workflow-triggers.py")
JOBS = "\njobs: {}\n"

FOUT = {
    "mapping": "on:\n  pull_request_target:\n    types: [opened]",
    "scalair": "on: pull_request_target",
    "lijst in flow-notatie": "on: [push, pull_request_target]",
    "lijst in bloknotatie": "on:\n  - push\n  - pull_request_target",
    "enkele quotes": "on: 'pull_request_target'",
    "gequote on-sleutel": '"on":\n  "pull_request_target": {}',
    "unicode-escape (review ronde 1)": 'on: "pull_request_\\u0074arget"',
    "gequote hekje voor on in flow-mapping (review ronde 1)": '{name: "a # b", on: pull_request_target, jobs: {}}',
    "anker": "x-events: &e [pull_request_target]\non: *e",
    "geen trigger": "name: leeg",
    "onleesbare YAML": "on: [push",
}
GOED = {
    "pull_request": "on:\n  pull_request:\n    types: [opened]",
    "alleen in commentaar": "# pull_request_target\non: push  # geen pull_request_target",
    "alleen in een waarde": "name: geen pull_request_target\non: [push, workflow_dispatch]",
}


class WorkflowTriggers(unittest.TestCase):
    def draai(self, inhoud, naam="proef.yml"):
        with tempfile.TemporaryDirectory() as map_:
            if inhoud is not None:
                tekst = inhoud if inhoud.startswith("{") else inhoud + JOBS
                pathlib.Path(map_, naam).write_text(tekst, encoding="utf-8")
            return subprocess.run([sys.executable, str(GUARD), map_], capture_output=True, text=True)

    def test_afgekeurd(self):
        for naam, inhoud in FOUT.items():
            with self.subTest(naam):
                uitkomst = self.draai(inhoud)
                self.assertEqual(uitkomst.returncode, 1, uitkomst.stderr)
                self.assertIn("::error::", uitkomst.stdout)

    def test_goedgekeurd(self):
        for naam, inhoud in GOED.items():
            with self.subTest(naam):
                uitkomst = self.draai(inhoud)
                self.assertEqual(uitkomst.returncode, 0, uitkomst.stdout + uitkomst.stderr)

    def test_yaml_extensie_en_lege_map(self):
        self.assertEqual(self.draai(FOUT["scalair"], "proef.yaml").returncode, 1)
        self.assertEqual(self.draai(None).returncode, 1)


if __name__ == "__main__":
    unittest.main()

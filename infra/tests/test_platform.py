"""Check the GitHub Actions job graph without Azure credentials."""

import unittest
from pathlib import Path

import yaml


ROOT = Path(__file__).resolve().parents[2]
STAGES = ["platform", "database", "messaging", "notifications", "observability", "applications"]


def workflow(name):
    path = ROOT / ".github" / "workflows" / name
    return yaml.load(path.read_text(encoding="utf-8"), Loader=yaml.BaseLoader)


class PlatformTests(unittest.TestCase):
    def test_job_dependencies(self):
        config = workflow("manage-platform.yml")
        self.assertEqual(config["on"]["schedule"], [{"cron": "30 2 * * *"}])
        self.assertEqual(len(config["jobs"]), 2 * len(STAGES))
        for operation, stages in [("apply", STAGES), ("destroy", reversed(STAGES))]:
            previous = None
            for stage in stages:
                name = f"{operation}-{stage}"
                job = config["jobs"][name]
                self.assertEqual(job.get("needs"), previous)
                self.assertEqual(job["uses"], "./.github/workflows/terraform-stage.yml")
                self.assertEqual(job["with"], {"stage": stage, "operation": operation})
                if operation == "destroy":
                    self.assertIn("!cancelled()", job["if"])
                    self.assertIn("github.event_name == 'schedule' || inputs.operation == 'destroy'", job["if"])
                    self.assertEqual(set(job["secrets"]), {"AZURE_CLIENT_ID", "AZURE_TENANT_ID", "AZURE_SUBSCRIPTION_ID"})
                elif previous is None:
                    self.assertIn("github.event_name == 'workflow_dispatch' && inputs.operation == 'apply'", job["if"])
                else:
                    self.assertNotIn("if", job)
                previous = name

    def test_stage_guards(self):
        steps = workflow("terraform-stage.yml")["jobs"]["terraform"]["steps"]
        commands = [s for s in steps if "run" in s]
        self.assertIn("(" + "|".join(STAGES) + ")", commands[0]["run"])
        for stage in STAGES:
            backend = (ROOT / "infra" / stage / "backend.tf").read_text(encoding="utf-8")
            self.assertIn(f'"terraform/dev/{stage}/terraform.tfstate"', backend)
        pushes = [s for s in commands if "docker push" in s["run"]]
        self.assertEqual(len(pushes), 4)
        for step in pushes:
            self.assertEqual(step["if"], "inputs.operation == 'apply' && inputs.stage == 'platform'")
        sql = next(s for s in commands if "az containerapp job start" in s["run"])
        self.assertEqual(sql["if"], "inputs.operation == 'apply' && inputs.stage == 'database'")
        self.assertEqual(commands[-1]["if"], "inputs.operation == 'destroy' && steps.state.outputs.managed == 'true'")


if __name__ == "__main__":
    unittest.main()

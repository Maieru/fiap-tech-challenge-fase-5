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
                self.assertNotIn("continue-on-error", job)
                self.assertEqual(job["uses"], "./.github/workflows/terraform-stage.yml")
                self.assertEqual(job["with"], {"stage": stage, "operation": operation})
                if operation == "destroy":
                    self.assertEqual(set(job["secrets"]), {"AZURE_CLIENT_ID", "AZURE_TENANT_ID", "AZURE_SUBSCRIPTION_ID"})
                if previous is not None:
                    self.assertNotIn("if", job)
                elif operation == "destroy":
                    self.assertEqual(job["if"], "github.event_name == 'schedule' || (github.event_name == 'workflow_dispatch' && inputs.operation == 'destroy')")
                else:
                    self.assertEqual(job["if"], "github.event_name == 'workflow_dispatch' && inputs.operation == 'apply'")
                previous = name

    def test_destroy_after_partial_cleanup(self):
        job = workflow("terraform-stage.yml")["jobs"]["terraform"]
        self.assertNotIn("continue-on-error", job)
        steps = job["steps"]
        for step in steps:
            self.assertNotIn("continue-on-error", step)
        conditions = {step["id"]: step["if"] for step in steps if "id" in step}
        self.assertEqual(conditions["blob"], "inputs.operation == 'destroy'")
        self.assertEqual(conditions["state"], "inputs.operation == 'destroy' && steps.blob.outputs.exists == 'true'")
        commands = {step["name"]: step["run"] for step in steps if "run" in step}
        init = commands["Terraform init"]
        self.assertIn('if [[ "$OPERATION" == destroy ]]', init)
        self.assertIn('cp "infra/$STAGE"/{backend.tf,provider.tf,.terraform.lock.hcl}', init)
        for stage in STAGES:
            for filename in ("backend.tf", "provider.tf", ".terraform.lock.hcl"):
                self.assertTrue((ROOT / "infra" / stage / filename).is_file())
        self.assertIn('-chdir="$DESTROY_DIR" state list', commands["Verificar recursos no estado"])
        destroy = commands["Terraform destroy"]
        self.assertIn('-chdir="$DESTROY_DIR" destroy', destroy)
        self.assertIn("-parallelism=1", destroy)
        self.assertIn('-chdir="infra/$STAGE" apply', commands["Terraform apply"])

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

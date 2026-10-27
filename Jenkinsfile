
pipeline {
    agent any

    options {
        timestamps()
        skipDefaultCheckout(true)
    }

    stages {
        stage('Checkout') {
            steps {
                checkout scm
            }
        }

        stage('Restore') {
            steps {
                sh 'dotnet restore ChatApp.slnx'
            }
        }

        stage('Build') {
            steps {
                sh 'dotnet build ChatApp.slnx --configuration Release --no-restore'
            }
        }

        stage('Test') {
            steps {
                sh 'dotnet test ChatApp.slnx --configuration Release --no-build --logger "trx;LogFileName=ChatAppTests.trx" --results-directory TestResults'
            }
        }


        stage('Convert Test Results') {
            steps {
                sh '''
set -eu
python3 - <<'PY'
import xml.etree.ElementTree as ET
from pathlib import Path
import sys

trx_file = Path("TestResults/ChatAppTests.trx")
junit_file = Path("TestResults/ChatAppTests.junit.xml")

if not trx_file.is_file():
    sys.exit(f"ERROR: TRX report not found: {trx_file}")

ns = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
root = ET.parse(trx_file).getroot()

counters = root.find("t:ResultSummary/t:Counters", ns)
if counters is None:
    sys.exit("ERROR: TRX report has no test counters")

total = int(counters.get("total", "0"))
passed = int(counters.get("passed", "0"))
failed = int(counters.get("failed", "0"))
skipped = int(counters.get("notExecuted", "0"))

if total == 0:
    sys.exit("ERROR: TRX report contains zero tests")

suite = ET.Element("testsuite", {
    "name": "ChatApp.Api.Tests",
    "tests": str(total),
    "failures": str(failed),
    "errors": "0",
    "skipped": str(skipped),
    "time": "0"
})

results = root.findall(".//t:Results/t:UnitTestResult", ns)

if len(results) != total:
    sys.exit(
        f"ERROR: TRX counters report {total} tests, "
        f"but found {len(results)} individual results"
    )

for result in results:
    outcome = result.get("outcome", "Unknown")
    case = ET.SubElement(suite, "testcase", {
        "classname": result.get("testName", "ChatApp.Api.Tests").rsplit(".", 1)[0],
        "name": result.get("testName", "UnknownTest"),
        "time": "0"
    })

    if outcome == "Failed":
        failure = ET.SubElement(case, "failure", {
            "message": "Test failed"
        })
        details = result.find("t:Output/t:ErrorInfo/t:Message", ns)
        failure.text = details.text if details is not None else "See TRX report for details"
    elif outcome in ("NotExecuted", "Skipped"):
        ET.SubElement(case, "skipped")

ET.ElementTree(suite).write(
    junit_file, encoding="utf-8", xml_declaration=True
)

print(
    f"Converted {total} tests: {passed} passed, "
    f"{failed} failed, {skipped} skipped"
)
print(f"JUnit XML written to: {junit_file}")
PY
                '''
            }
        }


        stage('Publish API') {
            steps {
                sh 'dotnet publish ChatApp.Api/ChatApp.Api.csproj --configuration Release --no-restore --output publish/ChatApp.Api'
            }
        }


        stage('Stage API on Backend') {
            steps {
                sshagent(credentials: ['chatapp-backend-ssh']) {
                    sh '''
                        set -eu

                        ssh -o BatchMode=yes -o StrictHostKeyChecking=yes \
                            azureuser@10.10.2.4 \
                            'mkdir -p /home/azureuser/chatapp-staging/ChatApp.Api'

                        rsync -a --delete \
                            publish/ChatApp.Api/ \
                            azureuser@10.10.2.4:/home/azureuser/chatapp-staging/ChatApp.Api/
                    '''
                }
            }
        }
    }

    post {
        always {
            junit testResults: 'TestResults/ChatAppTests.junit.xml',
                  allowEmptyResults: true
        }

        success {
            archiveArtifacts artifacts: 'publish/ChatApp.Api/**',
                             fingerprint: true
        }
    }
}

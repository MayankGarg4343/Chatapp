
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

        stage('Deploy API') {
            steps {
                sshagent(credentials: ['chatapp-backend-ssh']) {
                    sh '''
                        set -eu

                        ssh -o BatchMode=yes -o StrictHostKeyChecking=yes \
                            azureuser@10.10.2.4 'bash -s' <<'REMOTE'
set -eu
umask 027

STAGING="/home/azureuser/chatapp-staging/ChatApp.Api"
RELEASES="/home/azureuser/chatapp-releases"
CURRENT="/home/azureuser/chatapp-current"
LOCK="/home/azureuser/.chatapp-deploy.lock"

exec 9>"$LOCK"
if ! flock -n 9; then
    echo "ERROR: Another deployment is already running."
    exit 1
fi

test -f "$STAGING/ChatApp.Api.dll"
test -f "$STAGING/ChatApp.Api.runtimeconfig.json"
test -f "$STAGING/ChatApp.Api.deps.json"
test -d "$RELEASES"
test -L "$CURRENT"

PREVIOUS="$(readlink -f "$CURRENT")"
case "$PREVIOUS" in
    "$RELEASES"/*) ;;
    *)
        echo "ERROR: Current release is outside the releases directory."
        exit 1
        ;;
esac

test -f "$PREVIOUS/ChatApp.Api.dll"

NEW_RELEASE="$RELEASES/release-$(date +%Y%m%d-%H%M%S)-$$"
mkdir "$NEW_RELEASE"

if ! rsync -a --delete "$STAGING/" "$NEW_RELEASE/"; then
    echo "ERROR: Failed to prepare the new release."
    exit 1
fi

test -f "$NEW_RELEASE/ChatApp.Api.dll"
test -f "$NEW_RELEASE/ChatApp.Api.runtimeconfig.json"
test -f "$NEW_RELEASE/ChatApp.Api.deps.json"

if ! diff -qr "$STAGING" "$NEW_RELEASE"; then
    echo "ERROR: New release verification failed."
    exit 1
fi

echo "Prepared release: $NEW_RELEASE"
echo "Previous release: $PREVIOUS"

switch_release() {
    target="$1"
    temp_link="${CURRENT}.tmp.$$"

    rm -f "$temp_link" || return 1
    ln -s "$target" "$temp_link" || return 1

    if ! mv -Tf "$temp_link" "$CURRENT"; then
        rm -f "$temp_link"
        return 1
    fi

    return 0
}

wait_for_api() {
    for attempt in $(seq 1 30); do
        if curl --fail --silent --show-error --max-time 2 \
            http://127.0.0.1:8080/ >/dev/null; then
            echo "API health check succeeded on attempt $attempt."
            return 0
        fi
        sleep 1
    done

    echo "ERROR: API did not become healthy within 30 seconds."
    return 1
}

rollback() {
    echo "ERROR: Deployment verification failed; rolling back."

    if ! switch_release "$PREVIOUS"; then
        echo "CRITICAL: Could not switch back to the previous release."
        return 1
    fi

    if sudo -n systemctl restart chatapp-api.service &&
       sudo -n systemctl is-active --quiet chatapp-api.service &&
       wait_for_api; then
        echo "Rollback succeeded; previous release is healthy."
    else
        echo "CRITICAL: Rollback occurred, but recovery verification failed."
        return 1
    fi
}

if ! switch_release "$NEW_RELEASE"; then
    echo "ERROR: Could not activate the new release."
    exit 1
fi

if sudo -n systemctl restart chatapp-api.service &&
   sudo -n systemctl is-active --quiet chatapp-api.service &&
   wait_for_api; then
    echo "Deployment succeeded: $NEW_RELEASE"
    echo "Previous release retained: $PREVIOUS"
else
    if rollback; then
        exit 1
    else
        echo "CRITICAL: Manual recovery may be required."
        exit 2
    fi
fi
REMOTE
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

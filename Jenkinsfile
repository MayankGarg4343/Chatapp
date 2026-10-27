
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
                    python3 - <<'PY'
                    import xml.etree.ElementTree as ET
                    from pathlib import Path

                    trx_file = Path("TestResults/ChatAppTests.trx")
                    junit_file = Path("TestResults/ChatAppTests.junit.xml")

                    if not trx_file.exists():
                        raise SystemExit(f"TRX file not found: {trx_file}")

                    root = ET.parse(trx_file).getroot()
                    ns = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}

                    counters = root.find(".//t:Counters", ns)
                    if counters is None:
                        raise SystemExit("No test counters found in TRX report")

                    total = int(counters.get("total", "0"))
                    failed = int(counters.get("failed", "0"))
                    passed = int(counters.get("passed", "0"))
                    skipped = int(counters.get("notExecuted", "0"))

                    suite = ET.Element("testsuite", {
                        "name": "ChatApp.Api.Tests",
                        "tests": str(total),
                        "failures": str(failed),
                        "skipped": str(skipped),
                        "errors": "0"
                    })

                    results = root.findall(".//t:UnitTestResult", ns)
                    definitions = {
                        item.get("id"): item
                        for item in root.findall(".//t:UnitTest", ns)
                    }

                    for result in results:
                        test = ET.SubElement(suite, "testcase", {
                            "classname": "ChatApp.Api.Tests",
                            "name": result.get("testName", "Unknown test")
                        })

                        outcome = result.get("outcome", "").lower()
                        if outcome == "failed":
                            failure = ET.SubElement(test, "failure", {
                                "message": "Test failed"
                            })
                            output = result.find("t:Output/t:ErrorInfo/t:Message", ns)
                            if output is not None and output.text:
                                failure.text = output.text
                        elif outcome in ("notexecuted", "pending"):
                            ET.SubElement(test, "skipped")

                    ET.ElementTree(suite).write(
                        junit_file, encoding="utf-8", xml_declaration=True
                    )

                    print(
                        f"TRX converted: {passed} passed, "
                        f"{failed} failed, {skipped} skipped, {total} total"
                    )
                    print(f"JUnit report created: {junit_file}")
                    PY
                '''
            }
        }

        stage('Publish API') {
            steps {
                sh 'dotnet publish ChatApp.Api/ChatApp.Api.csproj --configuration Release --no-restore --output publish/ChatApp.Api'
            }
        }
    }

    post {
        always {
            junit testResults: 'TestResults/ChatAppTests.junit.xml',
                  allowEmptyResults: true
        }
    }
}

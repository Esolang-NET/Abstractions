# Workflow Guidelines

- **Working Directory**: Always ensure the current working directory is the solution root (containing `global.json` and the `.slnx` solution file) before executing `dotnet` commands. This is critical for correct SDK version resolution and dependency management.

### Collecting Code Coverage

To run tests and collect code coverage, note that coverage must stay at line/branch 100%. Reports go to the solution-level `TestResults` directory via an absolute `--results-directory` (`--coverage-output` is a file path resolved from the test host's working directory and cannot be used as a directory); each test host writes its own `*.cobertura.xml` there. On Windows use `"$PWD\TestResults"` and pass the report paths from `Get-ChildItem TestResults\*.cobertura.xml`:

```bash
rm -rf TestResults
dotnet test -f net11.0 -- \
    --results-directory "$PWD/TestResults" \
    --coverage --coverage-output-format cobertura
python3 .github/scripts/check_coverage.py \
    --min-line 100 --min-branch 100 \
    --require-assembly Esolang.Generator.Abstractions \
    --require-assembly Esolang.Interpreter.Abstractions \
    --require-assembly Esolang.Processor.Abstractions \
    --require-assembly Esolang.Processor.Extensions.IO \
    TestResults/*.cobertura.xml
```

This mirrors the `coverage` job in `.github/workflows/dotnet.yml`, which also asserts the number of reports so the union cannot silently shrink.

---
verified: 2026-12-22
pins:
  - external SQL-Server 2025 (mcr.microsoft.com/mssql/server:2025-latest, CU11-GDR1 on 2026-12-22)
source: https://github.com/microsoft/mssql-docker/issues/974 (closed) and https://github.com/microsoft/mssql-docker/issues/977 (open), read 2026-12-22; the container's output in both attempts of this repository's CI run 46879523296 (2026-12-02), and the runner image and kernel in the logs of its Linux jobs of 2026-11-29 to 2026-12-04
turned-on: issue 377, SqlServerStart (a container that exits while it starts is replaced, three times at most)
test: none, a crash that cannot be had on demand; SqlServerStartTests holds what is done about it
---

# KB-097. SQL Server 2025's Linux image crashes in some of its starts, one to two seconds in, until CU12

`sqlservr` ends with "This program has encountered a fatal error", `Reason: 0x00000002`, `Last errno: 11`, a stack of
`sqlpal.dll`, `lsasrv.dll` and `lsass.exe`, and the container exits with code 1 before it writes an errorlog.
Testcontainers reports `ContainerNotRunningException`. A second form has `Reason: 0x00000006` and `AppLoader.exe`.

- **How often**, as issue 974's reporter measured with CU9 on the Ubuntu 24.04 base: 4 of 240 starts one after the
  other, 10 of 120 with three at once. The Ubuntu 22.04 base had none in 120, and later comments report it there too, less often.
- **Not the runner.** Both crashes here were on runner image `20261122.9.1`, kernel `7.0.0-1020-azure`, and 90 Linux
  jobs passed on that image and kernel in the same days.
- **The fix** is announced in issue 974 for SQL Server 2025 CU12 and 2022 CU29. On 2026-12-22 `2025-latest` is
  the `2025-CU11-GDR1-ubuntu-24.04` image and there is no CU12 tag, so pinning a tag does not help yet.
- A fresh container started right after usually starts (issue 977).

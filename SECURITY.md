# Security Policy

> [!NOTE]
> NETworkManager is a free, open-source project maintained in my spare time. There is **no warranty**, **no paid support**, and **no guaranteed response time**. I do my best to address security issues, but please understand that fixes depend on my available free time.

## Supported Versions

Only the latest release is considered for security fixes. Please ensure you are using the most recent version before reporting a vulnerability.

| Version | Supported          |
| ------- | ------------------ |
| Latest  | :white_check_mark: |
| Older   | :x:                |

## Reporting a Vulnerability

> [!IMPORTANT]
> Please **do not** open a public GitHub issue for security vulnerabilities.

If you discover a security vulnerability in NETworkManager, please report it responsibly through [GitHub Security Advisory](https://github.com/BornToBeRoot/NETworkManager/security/advisories/new).

### What to Include

To help me triage and fix the issue quickly, please provide:

- A clear description of the vulnerability
- Steps to reproduce the issue (a proof of concept, if available)
- Affected version(s) and your Windows version
- Potential impact (e.g., data exposure, remote code execution)
- Any suggested fixes or mitigations (optional)

### What to Expect

This project is maintained on a **best-effort basis** in my free time. That said, I take security seriously and will do my best to:

- Acknowledge your report as soon as I can.
- Work on a fix or mitigation when time permits.
- Publish a security advisory once a fix is released.
- Credit you in the release notes and the advisory (unless you prefer to remain anonymous).

Please be patient — there are no guaranteed timelines.

### Scope

The following are in scope for security reports:

- NETworkManager application code (all modules in `Source/`)
- Profile encryption and credential handling
- Network communication and protocol implementations
- Installer and update mechanisms
- Dependencies shipped with the application (if a dependency is affected, please also report it to its project)

The following are **out of scope**:

- Third-party tools launched by NETworkManager (e.g., PuTTY, TigerVNC)
- The documentation website ([borntoberoot.net/NETworkManager](https://borntoberoot.net/NETworkManager))
- Social engineering attacks

## Code Signing and Verification

Official releases are signed via [SignPath.io](https://signpath.io/) with a certificate of the [SignPath Foundation](https://signpath.org/), see the [code signing policy](https://borntoberoot.net/NETworkManager/download#code-signing-policy). Only use signed binaries from the official [GitHub Releases](https://github.com/BornToBeRoot/NETworkManager/releases) page or a trusted package manager (`winget`, `choco`), and compare the SHA-256 checksum of the download with the one published with the release (see [Verify your download](https://borntoberoot.net/NETworkManager/download#verify-your-download)).

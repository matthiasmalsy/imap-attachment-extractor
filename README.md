# IMAP Attachment Export to OneDrive

## Overview

ImapAttachmentExtractor is a Windows application that exports named attachments
from a selected IMAP folder into an existing local OneDrive synchronization
folder. It does not modify, move, or delete email messages.

The application supports general IMAP accounts. It does not require Google
Cloud, OAuth application registration, or Gmail-specific APIs.

## End-User Documentation

For setup, provider configuration, execution, scheduling, file locations, and
troubleshooting, see [HOWTO.md](HOWTO.md).

## Requirements

- Windows 11 x64
- A signed-in OneDrive account with an existing local synchronization folder
- An IMAP account with a normal password or provider-issued app password
- An IMAP host that supports SSL on port `993` or STARTTLS on the provider's
  configured port
- .NET SDK 10 or later for building

The published application is self-contained, so the target PC does not need a
separate .NET installation.

## Build and Publish

Run this command from the repository root in PowerShell:

```powershell
.\scripts\publish.ps1
```

The script restores the required NuGet packages and publishes two
self-contained Windows x64 executables in Release mode: the interactive console
application and a windowless scheduled-task launcher. Both are written to
`artifacts\win-x64` together with `HOWTO.md`.

The publish script does not run tests.

To publish a versioned GitHub Release, push a `vX.Y.Z` tag for a commit on
`main`. GitHub Actions runs the solution tests, creates a ZIP of the
self-contained Windows x64 output, and attaches it to the release. Tags for
commits outside `main` and other branches are not released.


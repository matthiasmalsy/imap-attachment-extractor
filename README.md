# IMAP Attachment Export to OneDrive

## Overview

ImapAttachmentExtractor is a Windows application that exports named attachments
from a selected IMAP folder into an existing local OneDrive synchronization
folder. It does not modify, move, or delete email messages.

The application supports general IMAP accounts. It does not require Google
Cloud, OAuth application registration, or Gmail-specific APIs.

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

The script restores the required NuGet packages and publishes a
self-contained, single-file Windows x64 executable in Release mode. The output
is written to `artifacts\win-x64\ImapAttachmentExtractor.exe`, together with
`HOWTO.md`.

The publish script does not run tests.

## End-User Documentation

For setup, provider configuration, execution, scheduling, file locations, and
troubleshooting, see [HOWTO.md](HOWTO.md).

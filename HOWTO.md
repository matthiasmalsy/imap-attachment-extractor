# How to Set Up and Use ImapAttachmentExtractor

## Setup

Extract the published files together and open PowerShell in that directory.
The distribution contains the console executable, the windowless background
executable and this HOWTO. Run:

```powershell
.\ImapAttachmentExtractor.exe setup
```

The setup wizard asks for:

1. IMAP host
2. IMAP port
3. Security mode: SSL-on-connect or STARTTLS
4. User name
5. Normal password or app password
6. Existing local OneDrive folder

After a successful connection, the available IMAP folders are displayed.
The exact folder name shown by the setup wizard is saved as the export folder.
Setup saves settings only after the connection, sign-in, and folder opening
have succeeded.

The normal password or app password is protected with DPAPI for the current
Windows user and stored under
`%LOCALAPPDATA%\ImapAttachmentExtractor\credentials`. It is not written to
`config.json`.

If the provider offers app passwords, create and use one when possible.
Normal account passwords are also supported.

## Provider Configuration

### Gmail

For a personal Gmail account, use the following setup values:

- **IMAP host:** `imap.gmail.com`
- **IMAP port:** `993`
- **Security mode:** SSL-on-connect
- **User name:** The complete Gmail address
- **Password:** A Google app password

Google's connection settings are documented at
[IMAP, POP and SMTP for Gmail](https://developers.google.com/workspace/gmail/imap/imap-smtp).
IMAP is enabled for personal Google accounts.

To create an app password:

1. Enable
   [two-step verification](https://support.google.com/accounts/answer/185839)
   for the Google account.
2. Open
   [Create and manage app passwords](https://myaccount.google.com/apppasswords)
   and sign in again if requested.
3. Create an app password, for example named `ImapAttachmentExtractor`, and
   enter the generated code at setup as the password.

The password is currently displayed while it is entered. After changing the
Google account password, create a new app password and run setup again. App
passwords are not available for every account, particularly some managed or
highly protected accounts. See Google's
[app password help](https://support.google.com/accounts/answer/185833) for
details.

## Running

Run the application manually:

```powershell
.\ImapAttachmentExtractor.exe run
```

The first run processes all existing messages in the selected folder.
Later runs check the folder again. A local SQLite database prevents duplicate
exports.

Install or remove the Windows scheduled task:

```powershell
.\ImapAttachmentExtractor.exe install-task
.\ImapAttachmentExtractor.exe remove-task
```

Installation copies both executables and this HOWTO to
`%LOCALAPPDATA%\ImapAttachmentExtractor\app` and creates a task for the
current Windows user. It runs the windowless executable at sign-in and every
15 minutes, only while that user is signed in. Administrator privileges are
not normally required, although Windows policies can block task creation.
The task runs without elevated privileges and also runs on battery power.
The existing configuration, credentials, database and logs are not replaced.

The task name includes the user's Windows SID. Older versions and manually
created tasks use other names and are not changed or removed; disable or remove
those separately in Task Scheduler to avoid duplicate runs. `remove-task`
removes the current user's new task, not the application files or older tasks.
If installation reports a missing file, extract all distribution files together.

Configure allowed attachment extensions (case-insensitive) after setup:

```powershell
.\ImapAttachmentExtractor.exe extensions pdf,xml,p7m
```

Only listed extensions are saved. The default is `pdf,xml,p7m`; edit the list
to include any other types you need. Existing saved files are not renamed or
deleted. Re-running setup retains these settings.

Detailed per-message logging is off by default. To enable or disable it for
both manual and scheduled runs:

```powershell
.\ImapAttachmentExtractor.exe logdebug on
.\ImapAttachmentExtractor.exe logdebug off
```

Debug logs include message dates, sender addresses, subjects and attachment
actions, including messages without attachments. They do not include message
bodies or passwords. Logs contain personal information: protect them and
disable debug logging when no longer needed. Existing log entries are not
automatically deleted.

## Files and Troubleshooting

- New attachments are stored as
  `yyyyMMddHHmmss_<SenderDomain>_<OriginalName>`. The first sender address
  supplies the domain; `unknown` is used when no valid domain is available.
- Invalid Windows file-name characters are replaced.
- Colliding file names receive a numeric suffix.
- The IMAP `InternalDate` determines the timestamp in the file name.
- Inline images and messages without a regular named file attachment are not
  exported.
- The local SQLite database and protected credential files are stored under
  `%LOCALAPPDATA%\ImapAttachmentExtractor`.
- Daily log files are stored under
  `%LOCALAPPDATA%\ImapAttachmentExtractor\logs`.
- Background startup failures are also recorded in `background-errors.log`
  in that directory, and the task reports a nonzero result.
- Attachments that fail to export remain eligible for processing again on the
  next run.
- If the password or account details change, run setup again.
- To remove all local data, first run `remove-task`, then delete
  `%LOCALAPPDATA%\ImapAttachmentExtractor` and the published executable.

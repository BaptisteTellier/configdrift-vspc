# Config Drift for VSPC

A plugin for **Veeam Service Provider Console (VSPC) 9.4** that notes what changes in the configuration of the Veeam Backup & Replication servers you manage: jobs, infrastructure, security and restores, day by day, with the risky changes in front.

> This is a community project, not a Veeam product. Veeam does not support it. Try it in a lab first.

![Dashboard](docs/images/dashboard.png)

*All screenshots show sample data.*

## Pages

| Page | What it does |
|---|---|
| **Getting started** | Explains the plugin, and chooses which pages also appear in the *Home* menu of VSPC. |
| **Dashboard** | What needs a look first, the changes of all servers for each day, and a line for each backup server. |
| **Changes** | Every change as a list, to search, review and export to CSV or HTML. |
| **Compare** | One server on two days: only what is different in the end. |
| **Servers and schedule** | Which servers are scanned and how often, how long the history is kept, and the alarms. |

## Screenshots

**A day in detail**: each setting before and after, and why a change is risky. Mark it as reviewed, with a comment.

![The changes of a day](docs/images/details.png)

**Changes**: everything as a list.

![Changes](docs/images/changes.png)

**Compare**: two days of one server.

![Compare](docs/images/compare.png)

**Servers and schedule**

![Servers and schedule](docs/images/servers.png)

## How it works

Every 4 hours by default, the plugin reads the configuration of each backup server through VSPC's REST API proxying, and compares it with the last scan. **It only reads**: it never changes a backup server. The first scan of a server learns its configuration, and the changes start with the second one.

**What counts as risky.** A change that weakens the protection, for example:

- a job was deleted, disabled or taken off its schedule, or an object was taken out of it
- a retention became shorter, or an immutability was reduced or turned off
- an encryption, the configuration backup, a malware detection or multi-factor authentication was turned off
- a user or group became an administrator

Each risky change can raise a VSPC alarm, which ends when somebody marks the change as reviewed.

The full list of what is watched, what is risky and what is not: **[docs/WHAT-IS-WATCHED.md](docs/WHAT-IS-WATCHED.md)**.

## Limits

- The REST API of the backup server does not tell who changed a setting. The plugin says between which two scans it happened. For restores it gives the time and, from version 13 on, the user.
- A change that is taken back between two scans is not seen.
- What the REST API does not offer is not watched, such as tape, SureBackup labs and registry values. Version 12 offers less than version 13: no users, roles and security settings.

## Requirements

- VSPC 9.4, and a **Portal Administrator** who installs the plugin. Only Portal Administrators can use it.
- Veeam Backup & Replication servers with REST API 1.2 or later (version 13 has 1.3), and a VSPC management agent 9.4 on each.

## Install

1. Download `BaptisteTellier.Plugin.ConfigDrift.<version>.nupkg` from the **[latest release](https://github.com/BaptisteTellier/configdrift-vspc/releases/latest)**.
2. In VSPC, open **Configuration > Plugin Library > Catalog > Upload Custom Plugin** and choose the file.

The requirements in detail, the checks and the troubleshooting are in **[docs/INSTALL.md](docs/INSTALL.md)**.

## License

- The code of this project is under the [MIT License](LICENSE), with the exceptions in [NOTICE.md](NOTICE.md).
- The Veeam UI Kit, which the built package includes, is **not** covered by the MIT License. It is Veeam's proprietary UI Kit, licensed under [LICENSE-VEEAM-SDK.txt](LICENSE-VEEAM-SDK.txt).
- Veeam's plugin SDK is not covered by the MIT License either, and this repository does not publish it. The parts of it that the package needs to run stay the property of Veeam.

Veeam, Veeam Service Provider Console and Veeam Backup & Replication are trademarks of Veeam Software.

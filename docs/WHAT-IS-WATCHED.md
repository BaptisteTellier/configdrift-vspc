# What Config Drift watches, and what it calls risky

Each change belongs to one **category**: Job, Server or Restore. **Risky** is an extra mark on a Job or Server change that weakens the protection. The dashboard shows a risky change as *risky* instead of under its category.

This page describes version 0.2.0.

## What is watched

| Category | Objects |
|---|---|
| **Job** | Jobs, protection groups, global VM exclusions |
| **Server**: infrastructure | The backup server itself (name, build, patches, database, platform), managed servers, backup proxies, backup repositories, scale-out repositories, external repositories, WAN accelerators, mount servers, high availability cluster |
| **Server**: settings | Configuration backup, general options, network traffic rules, license |
| **Server**: security | Malware detection, schedule of the Security & Compliance Analyzer, security settings, users and groups, roles, credentials, cloud credentials, encryption passwords, KMS servers |
| **Restore** | Restores of VMs, files, disks, application items, agents, file shares, Entra ID and databases, Instant Recovery, published backup content, failover and failback |

For Job and Server, the plugin notes what was added, removed or changed, with each setting before and after. Passwords, keys and other secrets are never stored.

What a server offers depends on its version. The plugin skips what the REST API of an older version does not have.

## What is risky

| Subject | Change |
|---|---|
| **Jobs** | A job was deleted or disabled |
| | A job no longer runs on a schedule |
| | An object was taken out of a job, or excluded from it |
| **Scope** | A protection group was deleted or disabled |
| | A VM was added to the global exclusions |
| **Retention** | A retention became shorter |
| | The long-term retention (GFS) was reduced or turned off |
| **Storage** | A backup repository or a scale-out repository was removed |
| | An immutability was reduced or turned off |
| | The capacity tier, or the copy to it, was turned off |
| **Security** | An encryption was turned off |
| | Multi-factor authentication was turned off |
| | A malware detection was turned off |
| | The Security & Compliance Analyzer no longer runs every day |
| | A new user or group is an administrator, or an existing one became an administrator |
| **Server** | The configuration backup was turned off |
| | The license is no longer valid |

The direction counts: a longer retention is not risky, a shorter one is.

## Alarms

Each risky change raises a VSPC alarm with the severity **Warning**. When one scan of a server finds more than 10 risky changes, they share one alarm. The alarm ends when somebody marks its changes as reviewed. The alarms are on by default; turn them off in **Servers and schedule**.

## What is not risky

These changes are in the history, but have no risky mark and raise no alarm:

- Restores of any kind, failovers included.
- A backup proxy, managed server, external repository, credentials record or KMS server that was removed.
- A retention whose type changed, such as from days to restore points: the two numbers cannot be compared.

## What is not reported

- **Values that change by themselves**, such as states, sizes, free space, the last and next run, and the used part of the license.
- **Changes across an update of the REST API.** When a backup server is upgraded and its API revision changes, the plugin learns the configuration again. It reports the new build, but not the other changes since the last scan, and says so in the notes of the scan.
- **Changes taken back between two scans**, and what the REST API does not offer: see [Limits](../README.md#limits).

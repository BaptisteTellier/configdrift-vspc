# Installing Config Drift for VSPC

How to install the plugin **Config Drift** and check that it works.

## 1. Requirements

- Veeam Service Provider Console **9.4**, on Windows.
- A **Portal Administrator** account for the installation. The plugin reads VSPC and the backup servers with an API key that gets the rights of the account that installs it.
- Local port **33311** free on the VSPC server. It accepts only connections that present VSPC's certificate, and needs no firewall rule.
- On each backup server: a VSPC management agent **9.4**, and Veeam Backup & Replication with REST API 1.2 or later.
- REST API proxying must not be forbidden in VSPC. It is allowed by default.

The plugin sends nothing outside VSPC.

---

## 2. Get the package

Download `BaptisteTellier.Plugin.ConfigDrift.<version>.nupkg` from the [latest release](https://github.com/BaptisteTellier/configdrift-vspc/releases/latest). Compare its checksum with the one GitHub shows for the file:

```powershell
Get-FileHash .\BaptisteTellier.Plugin.ConfigDrift.0.2.0.nupkg
```

Every release is signed with the same certificate, `CN=Config Drift for VSPC, O=Baptiste Tellier`. Its SHA-256 fingerprint is:

```
6CA59A56C6213F0873058480E5BBBBA206CA4041CC712EFC55D7BD34C9971543
```

To read the signer of a package, with the .NET SDK:

```powershell
dotnet nuget verify --all .\BaptisteTellier.Plugin.ConfigDrift.0.2.0.nupkg -v n
```

The first *SHA256 hash* must be that fingerprint. The error `NU3018` is expected: the certificate is self-signed.

---

## 3. Install it in VSPC

1. Sign in to the VSPC portal as a **Portal Administrator**.
2. Open **Configuration**, then **Plugin Library > Catalog**.
3. Click **Upload Custom Plugin** and choose the package.
4. Follow the installation in the notification bell.
5. Open **Config Drift**. Its **Getting started** page explains the plugin, and chooses which pages also appear in the *Home* menu of the portal. Reload the portal to see its menu change.

**To update**, install the package with the higher version over the old one. VSPC refuses a lower version. The history, the reviews and the settings stay.

---

## 4. Check the installation

1. Open **Servers and schedule**. The first scans start by themselves within a few minutes. **Scan all servers** starts them at once. Each server should end as *Completed*.
2. Scan a server a second time without a change. Nothing new should appear on the **Dashboard**.
3. Change something harmless on the server, such as the description of a job, and scan again. The change appears on the line of the server.

---

## 5. Troubleshooting

| Symptom | Likely cause | What to do |
|---|---|---|
| The installation fails on the signature | The package was changed after it was signed, or your VSPC refuses self-signed certificates | Download it again and compare its checksum. |
| The plugin stays "Disconnected" | The service did not start, or another program uses port 33311 | Read `logs` in `%ProgramData%\Veeam\Veeam Availability Console\Plugins\Config Drift`, then disable and enable the plugin. |
| A server is missing | VSPC does not manage it, or VSPC has not read its data yet | Connect it to VSPC, and wait for the first data. |
| All scans fail | The plugin's API key is missing or is not a Portal Administrator's, or REST API proxying is forbidden | Change the REST API key of the plugin in the catalog, as a Portal Administrator. |
| The scans of one server fail | Its management agent is offline or older than 9.4 | Open the reason behind *Failed*, and update or restart the agent. |
| *Completed* with a warning | A part of the configuration could not be read, or was learned anew after an update of the server | Open the reason behind the status. The part that was not read keeps its last state. |
| No user for a restore | The backup server runs version 12 | Nothing: only version 13 tells it. |

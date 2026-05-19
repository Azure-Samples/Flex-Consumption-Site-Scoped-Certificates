<!--
---
name: Azure Functions Flex Consumption — Site-Scoped Certificates (C#)
description: Provision an Azure Functions Flex Consumption app with site-scoped certificates enabled, deploy two HTTP-triggered C# functions that load a private certificate from disk and read a secret from app settings, all using the Azure Developer CLI (azd).
page_type: sample
languages:
- csharp
- bicep
products:
- azure
- azure-functions
- entra-id
urlFragment: flex-consumption-site-scoped-certificates
---
-->

# Azure Functions Flex Consumption — Site-Scoped Certificates

[![Open in GitHub Codespaces](https://github.com/codespaces/badge.svg)](https://codespaces.new/Azure-Samples/Flex-Consumption-Site-Scoped-Certificates)

This sample shows how to use the new **site-scoped certificates** feature in [Azure Functions Flex Consumption](https://learn.microsoft.com/azure/azure-functions/flex-consumption-plan). With site-scoped certificates, TLS/SSL certificates are scoped to your individual function app rather than shared across all apps in the same webspace, and access to a certificate from your code is controlled per certificate using the **Accessible to app code** toggle (instead of the legacy `WEBSITE_LOAD_CERTIFICATES` app setting).

The sample provisions an Azure Functions Flex Consumption app with `siteScopedCertificatesEnabled` turned on and deploys two HTTP-triggered C# (isolated) functions:

| Function | Description |
| --- | --- |
| `LoadCertInfo` | Loads a private certificate (`.pfx`) from `/var/ssl/private/<thumbprint>.p12` and returns its details. Used to verify that a site-scoped certificate marked **Accessible to app code** is reachable from the function runtime. |
| `LoadSecretInfo` | Reads the value of the `mysecretappsetting` app setting and returns it. Used to validate that app settings are working in your deployment. |

> **Important:** Site-scoped certificates are in **preview**. They are only available on Flex Consumption apps created with `siteScopedCertificatesEnabled: true`. Existing apps don't currently have a migration path. For full feature documentation see the docs PR: [Add site-scoped certificates documentation for Flex Consumption plan](https://github.com/MicrosoftDocs/azure-docs/pull/128469).

## How site-scoped certificates work in Flex Consumption

- Certificates are added per app from the Azure Portal (**Settings → Certificates**) as one of:
  - Uploaded private certificate (`.pfx`)
  - Imported from Azure Key Vault
  - Uploaded public certificate (`.cer`)
- For each certificate, use the **... → Make accessible to app code** action to expose it to the runtime. The `WEBSITE_LOAD_CERTIFICATES` app setting is **not** used.
- On Flex Consumption (Linux), accessible certificates are written to disk on every instance:

  | Certificate type | Path |
  | --- | --- |
  | Private certificates (`.pfx`) | `/var/ssl/private/<thumbprint>.p12` |
  | Public certificates (`.cer`)  | `/var/ssl/certs/<thumbprint>.der` |

- Current limits per app: **3** private certificates and **3** public certificates (across all sources).

The [`LoadCertInfo`](./src/LoadCertInfo.cs) function in this sample demonstrates the recommended pattern: load the certificate from `/var/ssl/private/<thumbprint>.p12` rather than from a Windows certificate store.

## Architecture

Resources provisioned by [`infra/main.bicep`](./infra/main.bicep):

```
Resource Group
├── Log Analytics Workspace
├── Application Insights
├── Storage Account (for the deployment package, MI auth only)
├── App Service Plan (Flex Consumption, FC1)
└── Function App (Flex Consumption, siteScopedCertificatesEnabled = true)
    └── System-assigned managed identity
        ├── Storage Blob/Queue/Table Data roles on the storage account
        └── Monitoring Metrics Publisher on Application Insights
```

![Resources described above in the resource group](./infra/resources.png)

## Prerequisites

- An [Azure subscription](https://azure.microsoft.com/free/)
- The [Azure Developer CLI (`azd`)](https://learn.microsoft.com/azure/developer/azure-developer-cli/install-azd)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Azure Functions Core Tools v4](https://learn.microsoft.com/azure/azure-functions/functions-run-local) (for running locally)
- A certificate in `.pfx` format that you can upload to the function app (only needed to test `LoadCertInfo` end-to-end)

## Repository layout

```
.
├── azure.yaml                # azd service definition
├── infra/                    # Bicep infrastructure (main.bicep, modules, parameters)
│   ├── main.bicep
│   ├── main.parameters.json
│   ├── functionapp.bicep     # Flex Consumption app w/ siteScopedCertificatesEnabled
│   └── rbac.bicep
└── src/                      # .NET 8 isolated worker function app
    ├── app.csproj
    ├── Program.cs
    ├── LoadCertInfo.cs       # Loads a site-scoped certificate from /var/ssl/private
    └── LoadSecretInfo.cs     # Reads the mysecretappsetting app setting
```

## Deploy with `azd`

From the repository root:

```bash
azd auth login
azd up
```

When prompted, supply:

- **Environment name** — used by `azd` to track the deployment.
- **Azure subscription**.
- **Azure location** — only Flex Consumption regions are listed. To see the current list run `az functionapp list-flexconsumption-locations`.

`azd up` provisions the resources in [`infra/`](./infra/) and deploys the function code in [`src/`](./src/).

To remove everything afterwards:

```bash
azd down --purge
```

## Configure a site-scoped certificate

After `azd up` completes:

1. In the [Azure portal](https://portal.azure.com/), open the function app that was created.
2. In the left menu, expand **Settings** and select **Certificates**.
3. Select **Bring your own certificates (.pfx) → + Add certificate**.
4. Upload your `.pfx` (or import from Key Vault), provide a friendly name and password, **Validate**, then **Add**.
5. In the certificates list, select **... → Make accessible to app code** for the new certificate.
6. Copy the certificate **Thumbprint** — you'll pass it to the `LoadCertInfo` function.

Within a few seconds the platform writes the certificate to `/var/ssl/private/<thumbprint>.p12` on every running instance.

## Test the deployed functions

Get the function host URL and a function key from the portal (**Function App → Functions → App keys**), then:

```bash
# LoadCertInfo — pass the thumbprint of the certificate you marked "Accessible to app code"
curl "https://<your-app>.azurewebsites.net/api/LoadCertInfo?thumbprint=<THUMBPRINT>&code=<FUNCTION_KEY>"

# LoadSecretInfo — first add an app setting named `mysecretappsetting` to the function app, then:
curl "https://<your-app>.azurewebsites.net/api/LoadSecretInfo?code=<FUNCTION_KEY>"
```

`LoadCertInfo` returns the certificate subject, issuer, validity dates, key algorithm/size and Subject Alternative Names. `LoadSecretInfo` returns the value of `mysecretappsetting`.

## Run locally

`LoadSecretInfo` works locally as long as the `mysecretappsetting` value is present in `src/local.settings.json`. `LoadCertInfo` expects to read from the Linux Flex Consumption certificate path `/var/ssl/private/`, so it's best validated against a deployed app — the function does include a fallback that searches the local user's `My` certificate store for development convenience.

```bash
cd src
func start
```

## Deploy infrastructure only (without `azd`)

The Bicep templates can also be deployed directly with the Azure CLI:

```bash
az deployment sub create \
  --template-file infra/main.bicep \
  --parameters environmentName=mysitescopedcerts location=eastus2 \
  --location eastus2 \
  --name flexconsumption-sitescopedcerts
```

See [`infra/README.md`](./infra/README.md) for more options and validation/what-if examples.

## Resources

- [Azure Functions Flex Consumption considerations]([Considerations section for Flex Consumption has been updated](https://learn.microsoft.com/en-us/azure/azure-functions/flex-consumption-plan#considerations))
- [configuring site scoped certificates and considerations](https://learn.microsoft.com/en-us/azure/azure-functions/flex-consumption-how-to#configure-site-scoped-certificates)
- [Configuring site scoped certificates via infrastructure as code](https://learn.microsoft.com/en-us/azure/azure-functions/functions-infrastructure-as-code#site-scoped-certificates)

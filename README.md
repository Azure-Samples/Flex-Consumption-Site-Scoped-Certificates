# Azure Functions Flex Consumption Site Scoped Certificates

This repository contains test samples for configuring site scoped certificates for Azure Functions Flex Consumption apps.

Example bicep:

```bash
cd bicep
az deployment sub create \
  --template-file main.bicep \
  --parameters environmentName=test-sitescopedbrsouth location=brazilsouth \
  --location brazilsouth \
  --name flexconsumption-testsitescopedbrsouth
```

Deploy code to the function app, like the sample in `srcloadcert` folder.

Then configure certificates using the Azure Portal - bring your own PFX cert for example, make sure to select "accessible to app code" when configuring. Then call the LoadSecretInfo function endpoint in the app, passing in the thumbprint as a query parameter to test if it can load a cert.

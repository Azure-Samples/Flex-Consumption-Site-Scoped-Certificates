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
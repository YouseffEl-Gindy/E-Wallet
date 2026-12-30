-- Run once in the EWallet database on Azure, signed in as the Microsoft Entra admin.
-- Replace <app-name> with the name of the App Service. Its system-assigned identity must be on.
-- There is no password: Azure confirms who the app is (TDR-016).
CREATE USER [<app-name>] FROM EXTERNAL PROVIDER;
ALTER ROLE db_datareader ADD MEMBER [<app-name>];
ALTER ROLE db_datawriter ADD MEMBER [<app-name>];
-- Needed because the app applies its own migrations when it starts (TDR-012).
ALTER ROLE db_ddladmin ADD MEMBER [<app-name>];

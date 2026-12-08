SET NOCOUNT ON;
-- Removes only the MOCK activity rows inserted by mock-activity-insert.sql.
DELETE FROM DriverMessages WHERE Summary LIKE N'[[]MOCK]%';
DELETE FROM ControllerTransactions WHERE Detail LIKE N'{"mock":true%' AND TransactionSerial BETWEEN 900001 AND 900099;
SELECT (SELECT COUNT(*) FROM DriverMessages) AS Messages, (SELECT COUNT(*) FROM ControllerTransactions) AS Transactions;

SELECT
    ServiceType,
    COUNT(*) AS AntalPriser
FROM dbo.Prices
GROUP BY ServiceType
ORDER BY ServiceType;
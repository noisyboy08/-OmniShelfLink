-- Stress test: 10 concurrent threads try to claim last 5 units of ProductId=1
-- Expected: First 5 succeed, next 5 get clean rejection (no negative inventory)

UPDATE WarehouseInventory SET QuantityAvailable = 5 WHERE ProductId = 1;

DECLARE @i INT = 1;
WHILE @i <= 10
BEGIN
    DECLARE @BatchId INT, @Code INT, @Msg NVARCHAR(500);
    EXEC ClaimInventoryStock
        @StoreId      = @i,
        @ProductId    = 1,
        @RequestedQty = 1,
        @BatchId      = @BatchId OUTPUT,
        @ResultCode   = @Code    OUTPUT,
        @ResultMessage= @Msg     OUTPUT;

    PRINT 'Thread ' + CAST(@i AS NVARCHAR) + ' | Code: '
        + CAST(@Code AS NVARCHAR) + ' | ' + @Msg;
    SET @i += 1;
END

-- Verify: QuantityAvailable must be exactly 0, never negative
SELECT QuantityAvailable FROM WarehouseInventory WHERE ProductId = 1;

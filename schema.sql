IF DB_ID('StoreDb') IS NULL CREATE DATABASE StoreDb;
GO
USE StoreDb;
GO
CREATE TABLE Products (
    Id INT IDENTITY PRIMARY KEY,
    Name NVARCHAR(100) NOT NULL,
    Price DECIMAL(10,2) NOT NULL CHECK (Price >= 0),
    Stock INT NOT NULL CHECK (Stock >= 0)
);
CREATE TABLE Orders (
    Id INT IDENTITY PRIMARY KEY,
    CustomerName NVARCHAR(100) NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
);
CREATE TABLE OrderItems (
    Id INT IDENTITY PRIMARY KEY,
    OrderId INT NOT NULL REFERENCES Orders(Id),
    ProductId INT NOT NULL REFERENCES Products(Id),
    Quantity INT NOT NULL CHECK (Quantity > 0),
    UnitPrice DECIMAL(10,2) NOT NULL
);
INSERT INTO Products (Name, Price, Stock) VALUES
 (N'Keyboard', 49.99, 100), (N'Mouse', 19.99, 200), (N'Monitor', 179.00, 40);

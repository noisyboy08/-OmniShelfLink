INSERT INTO Products (ProductName, SKU, UnitWeightKg, UnitPriceINR, Category) VALUES
('Surf Excel 1kg',         'HUL-SE-1KG',   1.000, 185.00, 'Detergent'),
('Lux Soap 100g',          'HUL-LUX-100',  0.100,  35.00, 'Personal Care'),
('Tata Salt 1kg',          'TATA-SALT-1K', 1.000,  24.00, 'Staples'),
('Maggi Noodles 70g',      'NEST-MGI-70',  0.070,  14.00, 'Instant Food'),
('Parle-G 800g',           'PARLE-G-800',  0.800,  50.00, 'Biscuits'),
('Clinic Plus 175ml',      'HUL-CP-175',   0.175,  95.00, 'Personal Care'),
('Colgate 200g',           'COLGATE-200',  0.200, 110.00, 'Oral Care'),
('Lifebuoy 125g',          'HUL-LB-125',   0.125,  40.00, 'Personal Care'),
('Vim Bar 250g',           'HUL-VIM-250',  0.250,  35.00, 'Dishwash'),
('Rin Powder 500g',        'HUL-RIN-500',  0.500,  60.00, 'Detergent');

INSERT INTO WarehouseInventory (ProductId, QuantityAvailable, ReorderThreshold) VALUES
(1, 500, 100), (2, 1200, 200), (3, 800, 150),
(4, 2000, 400), (5, 600, 100), (6, 450, 80),
(7, 550, 100), (8, 1000, 200), (9, 700, 120), (10, 600, 100);

-- 25 real Pune Kirana store coordinates across 4 zones
INSERT INTO Stores (StoreName, OwnerName, PhoneNumber, Address, Latitude, Longitude,
    GeoLocation, ClusterZone) VALUES
-- NORTH ZONE (Baner, Aundh, Wakad)
('Ganesh General Store',   'Suresh Patil',   '9876543210', 'Shop 4, Baner Road, Baner',        18.5590, 73.7868, GEOGRAPHY::Point(18.5590,73.7868,4326), 'NORTH'),
('Mahalaxmi Kirana',       'Vijay More',     '9876543211', 'FC Road, Aundh',                   18.5515, 73.8077, GEOGRAPHY::Point(18.5515,73.8077,4326), 'NORTH'),
('Shree Ram Provision',    'Ramesh Jadhav',  '9876543212', 'Wakad Main Road, Wakad',           18.5985, 73.7619, GEOGRAPHY::Point(18.5985,73.7619,4326), 'NORTH'),
('Om Sai Stores',          'Prakash Shinde', '9876543213', 'Pimple Saudagar, Pune',            18.5974, 73.8069, GEOGRAPHY::Point(18.5974,73.8069,4326), 'NORTH'),
('Balaji Provisions',      'Dinesh Kulkarni','9876543214', 'Ravet Road, Pimpri',               18.6483, 73.7543, GEOGRAPHY::Point(18.6483,73.7543,4326), 'NORTH'),
('Laxmi General',          'Anil Wagh',      '9876543215', 'Kasarwadi, Pimpri-Chinchwad',      18.6260, 73.7879, GEOGRAPHY::Point(18.6260,73.7879,4326), 'NORTH'),
-- SOUTH ZONE (Sinhagad Road, Vadgaon, Ambegaon)
('Durga Provision Store',  'Sachin Bhosale', '9876543220', 'Sinhagad Road, Vadgaon Budruk',    18.4697, 73.8313, GEOGRAPHY::Point(18.4697,73.8313,4326), 'SOUTH'),
('Samarth Kirana',         'Nilesh Pawar',   '9876543221', 'Ambegaon BK, Pune',                18.4459, 73.8499, GEOGRAPHY::Point(18.4459,73.8499,4326), 'SOUTH'),
('Vitthal Stores',         'Santosh Mane',   '9876543222', 'Dhayari Phata, Sinhagad Rd',       18.4541, 73.8123, GEOGRAPHY::Point(18.4541,73.8123,4326), 'SOUTH'),
('New Mahalaxmi Kirana',   'Rajesh Gaikwad', '9876543223', 'Kondhwa Budruk, Pune',             18.4653, 73.8829, GEOGRAPHY::Point(18.4653,73.8829,4326), 'SOUTH'),
('Shankar Provision',      'Deepak Desai',   '9876543224', 'Narhe, Sinhagad Road',             18.4496, 73.8051, GEOGRAPHY::Point(18.4496,73.8051,4326), 'SOUTH'),
-- EAST ZONE (Hadapsar, Magarpatta, Manjri)
('Riddhi Siddhi Stores',   'Ajay Salve',     '9876543230', 'Hadapsar Main Road, Hadapsar',     18.5018, 73.9362, GEOGRAPHY::Point(18.5018,73.9362,4326), 'EAST'),
('Ganpati Provisions',     'Mahesh Kale',    '9876543231', 'Magarpatta City Road, Hadapsar',   18.5114, 73.9271, GEOGRAPHY::Point(18.5114,73.9271,4326), 'EAST'),
('Shivdurga Kirana',       'Pramod Nimkar',  '9876543232', 'Manjri Budruk, Solapur Rd',        18.4879, 73.9578, GEOGRAPHY::Point(18.4879,73.9578,4326), 'EAST'),
('Shubham General Store',  'Yogesh Thorat',  '9876543233', 'Undri, Pune',                      18.4673, 73.9003, GEOGRAPHY::Point(18.4673,73.9003,4326), 'EAST'),
('Jai Bhavani Stores',     'Ravi Jagtap',    '9876543234', 'Wanowrie, Camp Road',              18.4930, 73.8999, GEOGRAPHY::Point(18.4930,73.8999,4326), 'EAST'),
('Mauli Provisions',       'Santosh Pol',    '9876543235', 'Fursungi, Solapur Rd',             18.4737, 73.9312, GEOGRAPHY::Point(18.4737,73.9312,4326), 'EAST'),
-- WEST ZONE (Kothrud, Erandwane, Warje)
('Kothrud General Store',  'Anand Joshi',    '9876543240', 'Kothrud Main Road, Kothrud',       18.5074, 73.8077, GEOGRAPHY::Point(18.5074,73.8077,4326), 'WEST'),
('Shree Ganesh Kirana',    'Hemant Vaidya',  '9876543241', 'Law College Road, Erandwane',      18.5160, 73.8388, GEOGRAPHY::Point(18.5160,73.8388,4326), 'WEST'),
('Parvati Provision',      'Dilip Gokhale',  '9876543242', 'Warje Malwadi, Warje',             18.4856, 73.8077, GEOGRAPHY::Point(18.4856,73.8077,4326), 'WEST'),
('Venkatesh Stores',       'Sunil Chitale',  '9876543243', 'Karve Nagar, Kothrud',             18.4981, 73.8204, GEOGRAPHY::Point(18.4981,73.8204,4326), 'WEST'),
('New Shivaji Kirana',     'Girish Phadke',  '9876543244', 'Dahanukar Colony, Kothrud',        18.5062, 73.8019, GEOGRAPHY::Point(18.5062,73.8019,4326), 'WEST'),
-- CENTER ZONE (Shivajinagar, Deccan, Camp)
('City Provisions',        'Arun Deshpande', '9876543250', 'FC Road, Shivajinagar',            18.5308, 73.8474, GEOGRAPHY::Point(18.5308,73.8474,4326), 'NORTH'),
('Camp General Store',     'Vikas Pinto',    '9876543251', 'MG Road, Camp',                    18.5195, 73.8768, GEOGRAPHY::Point(18.5195,73.8768,4326), 'EAST'),
('Deccan Kirana Center',   'Mukund Sathe',   '9876543252', 'Deccan Gymkhana, Pune',            18.5185, 73.8404, GEOGRAPHY::Point(18.5185,73.8404,4326), 'WEST');

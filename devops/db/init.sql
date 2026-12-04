CREATE TABLE products (
    id integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    name varchar(120) NOT NULL CHECK (length(trim(name)) > 0),
    quantity integer NOT NULL CHECK (quantity >= 0),
    unit varchar(20) NOT NULL CHECK (length(trim(unit)) > 0)
);

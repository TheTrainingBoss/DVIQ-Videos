-- DVIQ Marketing Videos: sample dealership inventory schema (PostgreSQL 19)
-- Safe to run more than once.

CREATE TABLE IF NOT EXISTS vehicles (
    stock_number    varchar(12)   PRIMARY KEY,
    vin             char(17)      NOT NULL UNIQUE,
    model_year      integer       NOT NULL CHECK (model_year BETWEEN 1980 AND 2100),
    make            varchar(40)   NOT NULL,
    model           varchar(60)   NOT NULL,
    trim_level      varchar(60),
    body_style      varchar(30),
    exterior_color  varchar(40)   NOT NULL,
    interior_color  varchar(40),
    mileage         integer       NOT NULL DEFAULT 0 CHECK (mileage >= 0),
    price           numeric(10,2) NOT NULL CHECK (price > 0),
    drivetrain      varchar(10),
    engine          varchar(60),
    transmission    varchar(40),
    fuel_type       varchar(20),
    features        text[]        NOT NULL DEFAULT '{}',
    condition       varchar(10)   NOT NULL DEFAULT 'Used' CHECK (condition IN ('New', 'Used', 'CPO')),
    status          varchar(12)   NOT NULL DEFAULT 'Available',
    created_at      timestamptz   NOT NULL DEFAULT now()
);

CREATE TABLE IF NOT EXISTS vehicle_images (
    image_id      bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    stock_number  varchar(12)  NOT NULL REFERENCES vehicles (stock_number) ON DELETE CASCADE,
    shot_type     varchar(20)  NOT NULL,           -- front_3q, side, rear_3q, interior
    sort_order    integer      NOT NULL,
    mime_type     varchar(30)  NOT NULL,           -- image/jpeg, image/png
    width         integer,
    height        integer,
    image_data    bytea        NOT NULL,           -- the photo itself, stored as binary
    source        varchar(20)  NOT NULL DEFAULT 'ai',  -- ai, placeholder, upload
    prompt        text,
    created_at    timestamptz  NOT NULL DEFAULT now(),
    UNIQUE (stock_number, shot_type)
);

-- JPEG/PNG bytes are already compressed: store them out of line without trying to compress again.
ALTER TABLE vehicle_images ALTER COLUMN image_data SET STORAGE EXTERNAL;

CREATE INDEX IF NOT EXISTS ix_vehicle_images_stock ON vehicle_images (stock_number, sort_order);

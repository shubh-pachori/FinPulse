-- Core Database Tables for FinPulse

CREATE TABLE IF NOT EXISTS users (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    email VARCHAR(255) UNIQUE NOT NULL,
    password_hash VARCHAR(255) NOT NULL,
    created_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE IF NOT EXISTS portfolios (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id UUID REFERENCES users(id) ON DELETE CASCADE,
    name VARCHAR(100) NOT NULL,
    created_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE IF NOT EXISTS assets (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    portfolio_id UUID REFERENCES portfolios(id) ON DELETE CASCADE,
    ticker VARCHAR(20) NOT NULL,
    asset_type VARCHAR(10) NOT NULL, -- 'Stock' or 'Crypto'
    quantity NUMERIC(18, 8) NOT NULL,
    average_buy_price NUMERIC(18, 4) NOT NULL,
    created_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP,
    UNIQUE(portfolio_id, ticker)
);

CREATE TABLE IF NOT EXISTS transactions (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    portfolio_id UUID REFERENCES portfolios(id) ON DELETE CASCADE,
    ticker VARCHAR(20) NOT NULL,
    transaction_type VARCHAR(10) NOT NULL, -- 'Buy' or 'Sell'
    quantity NUMERIC(18, 8) NOT NULL,
    price_per_unit NUMERIC(18, 4) NOT NULL,
    transaction_date TIMESTAMP WITH TIME ZONE NOT NULL,
    created_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
);

-- Time-Series Price Ticks (Partitioned by Range on timestamp)
CREATE TABLE IF NOT EXISTS historical_prices (
    id UUID NOT NULL,
    ticker VARCHAR(20) NOT NULL,
    price NUMERIC(18, 4) NOT NULL,
    timestamp TIMESTAMP WITH TIME ZONE NOT NULL,
    PRIMARY KEY (ticker, timestamp)
) PARTITION BY RANGE (timestamp);

-- Range Partitions for 2026
CREATE TABLE IF NOT EXISTS historical_prices_y2026_q1 PARTITION OF historical_prices
    FOR VALUES FROM ('2026-01-01 00:00:00+00') TO ('2026-04-01 00:00:00+00');

CREATE TABLE IF NOT EXISTS historical_prices_y2026_q2 PARTITION OF historical_prices
    FOR VALUES FROM ('2026-04-01 00:00:00+00') TO ('2026-07-01 00:00:00+00');

CREATE TABLE IF NOT EXISTS historical_prices_y2026_q3 PARTITION OF historical_prices
    FOR VALUES FROM ('2026-07-01 00:00:00+00') TO ('2026-10-01 00:00:00+00');

CREATE TABLE IF NOT EXISTS historical_prices_y2026_q4 PARTITION OF historical_prices
    FOR VALUES FROM ('2026-10-01 00:00:00+00') TO ('2027-01-01 00:00:00+00');

-- Default Partition for fallback
CREATE TABLE IF NOT EXISTS historical_prices_default PARTITION OF historical_prices DEFAULT;

-- Portfolio Balances Table
CREATE TABLE IF NOT EXISTS daily_portfolio_balances (
    portfolio_id UUID REFERENCES portfolios(id) ON DELETE CASCADE,
    balance_date DATE NOT NULL,
    balance_amount NUMERIC(18, 4) NOT NULL,
    PRIMARY KEY (portfolio_id, balance_date)
);

-- RSS Feeds Table
CREATE TABLE IF NOT EXISTS rss_feeds (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    feed_url VARCHAR(500) NOT NULL UNIQUE,
    source_name VARCHAR(100) NOT NULL,
    created_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
);

-- Sentiment Articles Table
CREATE TABLE IF NOT EXISTS sentiment_articles (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    feed_id UUID REFERENCES rss_feeds(id) ON DELETE CASCADE,
    title VARCHAR(500) NOT NULL,
    article_url VARCHAR(1000) NOT NULL UNIQUE,
    published_date TIMESTAMP WITH TIME ZONE NOT NULL,
    sentiment_score NUMERIC(3, 2) NOT NULL, -- -1.0 to 1.0
    sentiment_label VARCHAR(10) NOT NULL,    -- 'Positive', 'Negative', 'Neutral'
    summary TEXT,
    created_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
);

-- Insert Default RSS Feeds for news ingestion
INSERT INTO rss_feeds (feed_url, source_name) VALUES
('https://finance.yahoo.com/news/rssindex', 'Yahoo Finance'),
('https://feeds.a.dj.com/rss/WSJcomUSBusiness.xml', 'Wall Street Journal'),
('https://www.cnbc.com/id/100003114/device/rss/rss.html', 'CNBC Business')
ON CONFLICT (feed_url) DO NOTHING;

-- Insert Seed User: admin@finpulse.com / password123
INSERT INTO users (id, email, password_hash) VALUES
('7c9e6679-7425-40de-944b-e07fc1f90ae7', 'admin@finpulse.com', '$2a$11$4P6Wspn4q.2w78C9XJ9WFeZ23jB28t8xQ1f76oX0O8YhQv.vIeB.u')
ON CONFLICT (email) DO NOTHING;

-- Insert Seed Portfolio
INSERT INTO portfolios (id, user_id, name) VALUES
('8c9e6679-7425-40de-944b-e07fc1f90ae8', '7c9e6679-7425-40de-944b-e07fc1f90ae7', 'Demo Portfolio')
ON CONFLICT (id) DO NOTHING;


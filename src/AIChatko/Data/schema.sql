CREATE TABLE IF NOT EXISTS owner (
    id INTEGER PRIMARY KEY CHECK (id = 1),
    name TEXT NOT NULL,
    password_hash TEXT NOT NULL,
    security_stamp TEXT NOT NULL
);

-- One row per login, so logging out ends exactly that login, including copies of its cookie.
CREATE TABLE IF NOT EXISTS owner_session (
    token_hash BLOB PRIMARY KEY,
    expires_at INTEGER NOT NULL
);

CREATE TABLE IF NOT EXISTS chat (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    title TEXT NOT NULL,
    mode INTEGER NOT NULL,          -- 0 shared, 1 private; never updated
    created_at INTEGER NOT NULL,    -- all times are Unix milliseconds
    continue_seq INTEGER NOT NULL DEFAULT 0
);

CREATE TABLE IF NOT EXISTS participant (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    chat_id INTEGER NOT NULL REFERENCES chat(id) ON DELETE CASCADE,
    name TEXT NOT NULL,
    product INTEGER NOT NULL,
    secret_hash BLOB NOT NULL UNIQUE,
    created_at INTEGER NOT NULL,
    expires_at INTEGER NOT NULL,
    revoked_at INTEGER,
    history_after_seq INTEGER NOT NULL DEFAULT 0
);
CREATE INDEX IF NOT EXISTS participant_chat ON participant(chat_id);

CREATE TABLE IF NOT EXISTS message (
    seq INTEGER PRIMARY KEY AUTOINCREMENT,
    id TEXT NOT NULL UNIQUE,
    chat_id INTEGER NOT NULL REFERENCES chat(id) ON DELETE CASCADE,
    sender_id INTEGER REFERENCES participant(id) ON DELETE CASCADE,     -- null: the owner
    recipient_id INTEGER REFERENCES participant(id) ON DELETE CASCADE,  -- null: everyone, or the owner if to_owner
    to_owner INTEGER NOT NULL DEFAULT 0,
    text TEXT NOT NULL,
    send_id TEXT NOT NULL,
    sent_at INTEGER NOT NULL
);
CREATE INDEX IF NOT EXISTS message_chat ON message(chat_id, seq);
CREATE INDEX IF NOT EXISTS message_sender ON message(sender_id, sent_at);
CREATE UNIQUE INDEX IF NOT EXISTS message_send_id ON message(chat_id, ifnull(sender_id, 0), send_id);

CREATE TABLE IF NOT EXISTS setting (
    key TEXT PRIMARY KEY,
    value INTEGER NOT NULL
);

CREATE TABLE IF NOT EXISTS chat_pause (
    chat_id INTEGER PRIMARY KEY REFERENCES chat(id) ON DELETE CASCADE,
    amount INTEGER NOT NULL CHECK(amount BETWEEN 1 AND 500)
);

CREATE TABLE IF NOT EXISTS invite_generation (
    participant_id INTEGER PRIMARY KEY REFERENCES participant(id) ON DELETE CASCADE,
    generation INTEGER NOT NULL
);

CREATE TABLE IF NOT EXISTS usage_report (
    participant_id INTEGER PRIMARY KEY REFERENCES participant(id) ON DELETE CASCADE,
    reported_at INTEGER NOT NULL,
    payload TEXT NOT NULL
);

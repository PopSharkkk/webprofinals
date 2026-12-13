-- Created by Redgate Data Modeler (https://datamodeler.redgate-platform.com)
-- Last modification date: 2026-12-13 06:58:58.982

-- tables
-- Table: bookmarks
CREATE TABLE bookmarks (
    user_id integer NOT NULL,
    project_post_id integer NOT NULL,
    created_at text NOT NULL DEFAULT (datetime('now')),
    CONSTRAINT bookmarks_pk PRIMARY KEY (user_id,project_post_id),
    CONSTRAINT user_bookmarks FOREIGN KEY (user_id)
    REFERENCES users (id)
    ON DELETE CASCADE,
    CONSTRAINT project_posts_bookmarks FOREIGN KEY (project_post_id)
    REFERENCES project_posts (id)
    ON DELETE CASCADE
);

-- Table: join_requests
CREATE TABLE join_requests (
    id integer NOT NULL CONSTRAINT join_requests_pk PRIMARY KEY AUTOINCREMENT,
    message text NOT NULL CHECK (length(trim(message)) > 0),
    status text NOT NULL CHECK (status IN ('pending', 'accepted', 'rejected', 'withdrawn')) DEFAULT 'pending',
    reviewed_at text,
    created_at text NOT NULL DEFAULT (datetime('now')),
    updated_at text NOT NULL DEFAULT (datetime('now')),
    applicant_id integer NOT NULL,
    open_role_id integer NOT NULL,
    CONSTRAINT user_join_requests FOREIGN KEY (applicant_id)
    REFERENCES users (id)
    ON DELETE CASCADE,
    CONSTRAINT role_join_requests FOREIGN KEY (open_role_id)
    REFERENCES open_roles (id)
    ON DELETE CASCADE
);

CREATE UNIQUE INDEX ux_join_requests_active
ON join_requests (open_role_id ASC, applicant_id ASC)
WHERE status IN ('pending', 'accepted');

-- Table: open_roles
CREATE TABLE open_roles (
    id integer NOT NULL CONSTRAINT open_roles_pk PRIMARY KEY AUTOINCREMENT,
    title text NOT NULL CHECK (length(trim(title)) > 0),
    description text,
    slot_count integer NOT NULL CHECK (slot_count > 0) DEFAULT 1,
    status text NOT NULL CHECK (status IN ('open', 'filled', 'closed')) DEFAULT 'open',
    created_at text NOT NULL DEFAULT (datetime('now')),
    updated_at text NOT NULL DEFAULT (datetime('now')),
    project_post_id integer NOT NULL,
    CONSTRAINT post_roles FOREIGN KEY (project_post_id)
    REFERENCES project_posts (id)
    ON DELETE CASCADE
);

-- Table: project_posts
CREATE TABLE project_posts (
    id integer NOT NULL CONSTRAINT project_posts_pk PRIMARY KEY AUTOINCREMENT,
    title text NOT NULL CHECK (length(trim(title)) > 0),
    category text NOT NULL CHECK (category IN ('hackathon', 'gemastik', 'pkm', 'course_project', 'other')),
    description text NOT NULL CHECK (length(trim(description)) > 0),
    event_name text,
    deadline_date text CHECK (deadline_date IS NULL OR date(deadline_date) IS deadline_date),
    status text NOT NULL CHECK (status IN ('open', 'closed', 'archived')) DEFAULT 'open',
    created_at text NOT NULL DEFAULT (datetime('now')),
    updated_at text NOT NULL DEFAULT (datetime('now')),
    owner_id integer NOT NULL,
    CONSTRAINT user_posts FOREIGN KEY (owner_id)
    REFERENCES users (id)
    ON DELETE CASCADE
);

-- Table: role_skills
CREATE TABLE role_skills (
    open_role_id integer NOT NULL,
    skill_id integer NOT NULL,
    CONSTRAINT role_skills_pk PRIMARY KEY (skill_id,open_role_id),
    CONSTRAINT open_role_skills FOREIGN KEY (open_role_id)
    REFERENCES open_roles (id)
    ON DELETE CASCADE,
    CONSTRAINT skill_open_roles FOREIGN KEY (skill_id)
    REFERENCES skills (id)
    ON DELETE CASCADE
);

-- Table: skills
CREATE TABLE skills (
    id integer NOT NULL CONSTRAINT skills_pk PRIMARY KEY AUTOINCREMENT,
    name text NOT NULL CHECK (length(trim(name)) > 0),
    category text NOT NULL CHECK (category IN ('engineering', 'design', 'data_ai', 'business', 'other'))
);

CREATE UNIQUE INDEX ux_skills_name
ON skills (name ASC)
;

-- Table: student_profiles
CREATE TABLE student_profiles (
    id integer NOT NULL CONSTRAINT student_profiles_pk PRIMARY KEY AUTOINCREMENT,
    full_name text NOT NULL CHECK (length(trim(full_name)) > 0),
    nrp text,
    major text,
    batch_year integer CHECK (batch_year IS NULL OR (batch_year >= 2000 AND batch_year <= 2100)),
    bio text,
    github_url text,
    portfolio_url text,
    is_open_to_team integer NOT NULL CHECK (is_open_to_team IN (0, 1)) DEFAULT 1,
    created_at text NOT NULL DEFAULT (datetime('now')),
    updated_at text NOT NULL DEFAULT (datetime('now')),
    user_id integer NOT NULL,
    CONSTRAINT user_profile FOREIGN KEY (user_id)
    REFERENCES users (id)
    ON DELETE CASCADE
);

CREATE UNIQUE INDEX ux_student_profiles_user
ON student_profiles (user_id ASC)
;

CREATE UNIQUE INDEX ux_student_profiles_nrp
ON student_profiles (nrp ASC)
WHERE nrp IS NOT NULL;

-- Table: student_skills
CREATE TABLE student_skills (
    student_profile_id integer NOT NULL,
    skill_id integer NOT NULL,
    proficiency text NOT NULL CHECK (proficiency IN ('beginner', 'intermediate', 'advanced')) DEFAULT 'intermediate',
    CONSTRAINT student_skills_pk PRIMARY KEY (student_profile_id,skill_id),
    CONSTRAINT student_profile_skills FOREIGN KEY (student_profile_id)
    REFERENCES student_profiles (id)
    ON DELETE CASCADE,
    CONSTRAINT skill_students FOREIGN KEY (skill_id)
    REFERENCES skills (id)
    ON DELETE CASCADE
);

-- Table: users
CREATE TABLE users (
    id integer NOT NULL CONSTRAINT users_pk PRIMARY KEY AUTOINCREMENT,
    username text NOT NULL CHECK (length(trim(username)) > 0),
    email text NOT NULL CHECK (length(trim(email)) > 0),
    password_hash text NOT NULL,
    last_login_at text,
    created_at text NOT NULL DEFAULT (datetime('now')),
    updated_at text NOT NULL DEFAULT (datetime('now'))
);

CREATE UNIQUE INDEX ux_users_username
ON users (username ASC)
;

CREATE UNIQUE INDEX ux_users_email
ON users (email ASC)
;

-- End of file.


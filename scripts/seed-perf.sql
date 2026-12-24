-- Taza Performance Seed Script (T13-05 / NFR-03)
-- Inserts 50,000 synthetic orders distributed across existing clients, statuses, categories, and deadlines.
-- Safe to run multiple times: deletes nothing and uses a dedicated PERF- order_no prefix.
--
-- Usage:
--   psql "$DATABASE_URL" -v ON_ERROR_STOP=1 -f scripts/seed-perf.sql
--   or via Docker Compose:
--   Get-Content scripts/seed-perf.sql | docker compose exec -T postgres psql -U taza -d taza -v ON_ERROR_STOP=1
--
-- Cleanup:
--   DELETE FROM orders WHERE order_no LIKE 'PERF-%';

DO $$
DECLARE
    v_client_ids uuid[];
    v_client_count int;
BEGIN
    SELECT array_agg(id ORDER BY id) INTO v_client_ids FROM clients;
    v_client_count := COALESCE(array_length(v_client_ids, 1), 0);

    IF v_client_count = 0 THEN
        INSERT INTO clients (id, code, name, type, phone, email, address, created_at)
        VALUES (
            gen_random_uuid(),
            'PERF-C001',
            'Perf Benchmark Client',
            'Company',
            '+251911000001',
            'perf@taza.local',
            'Addis Ababa',
            now()
        );
        SELECT array_agg(id ORDER BY id) INTO v_client_ids FROM clients;
        v_client_count := array_length(v_client_ids, 1);
    END IF;

    INSERT INTO orders (
        id,
        order_no,
        client_id,
        title,
        category,
        specifications,
        priority,
        deadline,
        status,
        previous_status,
        material_status,
        payment_terms,
        deposit_gate,
        deposit_percent,
        payment_status,
        sample_required,
        design_revisions,
        sample_revisions,
        assigned_designer_id,
        subtotal,
        discount,
        total_amount,
        created_at,
        row_version
    )
    SELECT
        gen_random_uuid(),
        'PERF-' || lpad(gs::text, 6, '0'),
        v_client_ids[((gs - 1) % v_client_count) + 1],
        'Perf Order #' || gs::text,
        (ARRAY['Printing', 'Garment', 'Mixed'])[((gs - 1) % 3) + 1],
        jsonb_build_object('source', 'seed-perf', 'batch', (gs / 1000)),
        (ARRAY['Low', 'Normal', 'High', 'Urgent'])[((gs - 1) % 4) + 1],
        (CURRENT_DATE - 180) + (gs % 360),
        (ARRAY[
            'PendingReview',
            'DesignInProgress',
            'ProofUploaded',
            'AwaitingDesignApproval',
            'DesignApproved',
            'SampleInProduction',
            'SampleReady',
            'AwaitingSampleApproval',
            'SampleApproved',
            'MassProductionActive',
            'ProductionCompleted',
            'ReadyForDelivery',
            'DeliveredAndClosed',
            'OnHold',
            'Cancelled'
        ])[((gs - 1) % 15) + 1],
        NULL,
        (ARRAY['NotDefined', 'External', 'AwaitingClientMaterial', 'Shortage', 'Ready'])[((gs - 1) % 5) + 1],
        (ARRAY['FullUpfront', 'Deposit', 'OnDelivery', 'Credit'])[((gs - 1) % 4) + 1],
        (ARRAY['BeforeDesign', 'BeforeProduction'])[((gs - 1) % 2) + 1],
        CASE WHEN ((gs - 1) % 4) = 1 THEN 50 ELSE 0 END,
        (ARRAY['Unpaid', 'Partial', 'Paid', 'CreditAuthorized', 'Overdue', 'RefundDue'])[((gs - 1) % 6) + 1],
        (gs % 2) = 0,
        (gs % 3),
        (gs % 2),
        NULL,
        round((500 + (gs % 50000))::numeric, 2),
        0.00,
        round((500 + (gs % 50000))::numeric, 2),
        now() - ((gs % 365) || ' days')::interval - ((gs % 86400) || ' seconds')::interval,
        1
    FROM generate_series(1, 50000) AS gs
    ON CONFLICT (order_no) DO NOTHING;

    ANALYZE orders;
END $$;

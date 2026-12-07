UPDATE companies c SET followed = true
WHERE NOT c.followed
    AND EXISTS (SELECT 1 FROM journal j WHERE j.company = c.ticker AND j.action = 'add-company')
    AND NOT EXISTS (SELECT 1 FROM journal j WHERE j.company = c.ticker AND j.action = 'stop-following-company');

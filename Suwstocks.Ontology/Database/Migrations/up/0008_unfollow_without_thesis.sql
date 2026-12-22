UPDATE companies SET followed = false
WHERE followed AND ticker NOT IN (SELECT company FROM theses WHERE sentence IS NOT NULL);

UPDATE observations SET stage = 'announced' WHERE stage = 'open-option';

UPDATE observations SET stage = 'rolling-out' WHERE stage = 'in-progress';

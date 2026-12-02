UPDATE 
	[UWGB].[Staff] 
SET 
	fName = COALESCE(@fName, fName),
	mName = COALESCE(@mName, mName),
	lName = COALESCE(@lName, lName),
	position = COALESCE(@position, position),
	email = COALESCE(@email, email)
WHERE 
	id = @id

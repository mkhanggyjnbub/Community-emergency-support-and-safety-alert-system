# Profile address catalog

`profile-addresses.json` is the runtime source of province and ward options.

The catalog also includes the two-digit province code and five-digit commune
code used by managed notification targeting. Administrative codes originate
from Decision 19/2025/QD-TTg and are packaged from the CC BY 4.0 open dataset
published by Dia Chi Viet (https://diachiviet.com/du-lieu-mo/). Keep codes as
strings so leading zeroes are preserved.
It is a top-level array of objects: `[{ "name": "Vĩnh Long", "wards": ["Trà Ôn"] }]`.
The current supplied catalog contains 34 provinces/cities and 3321 wards/communes/
special administrative units. Names omit administrative prefixes for storage.

Edit this JSON directly when updating the catalog. Each province name must be
unique and contain a non-empty list of unique, non-empty ward names. The API
loads and validates the file at startup; restart the backend after changing it.
No Excel file or import script is needed. The file is copied into build/publish
output. For a deployed API, update its `Data/profile-addresses.json` and restart.

`GET /api/profile/address-options` returns the catalog to authenticated clients.
Profile updates must send a valid `Province - Ward` string in the existing
address field. Saving a user profile requires a complete name, phone, gender,
date of birth and valid catalog address; clearing required fields is rejected.
Existing complete values may be retained by a partial API request. Staff profiles
require their supported name/phone fields and do not have user address/DOB fields.
This configuration does not create or modify database schema and
does not automatically rewrite previously saved addresses.

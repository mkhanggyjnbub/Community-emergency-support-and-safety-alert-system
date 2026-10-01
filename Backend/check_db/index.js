const { Client } = require('pg');
const client = new Client({
  connectionString: 'postgresql://neondb_owner:npg_K9jqr1nCdvUW@ep-muddy-dust-azwp6xow.c-3.ap-southeast-1.aws.neon.tech/neondb?sslmode=require'
});
async function test() {
  await client.connect();
  const res = await client.query("SELECT email, password_hash, status FROM staff WHERE email = 'demo.admin@example.test'");
  console.log(res.rows);
  await client.end();
}
test();

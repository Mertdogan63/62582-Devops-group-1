require('dotenv').config();

module.exports = {
  hightlyFootballApiKey: process.env.API_FOOTBALL_KEY,
  hightlyFootballURL: process.env.API_URL,
  KESTREL_CERTIFICATE_PATH: process.env.KESTREL_CERTIFICATE_PATH,
  KESTREL_CERTIFICATE_PASSWORD: process.env.KESTREL_CERTIFICATE_PASSWORD
};
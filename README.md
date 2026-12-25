# Al-Boomeh

## Run it

1. Clone the repository.
2. Copy `Al-Boomeh/appsettings.Example.json` to `Al-Boomeh/appsettings.json`.
3. Open `appsettings.json` and fill in four values:
   - `ConnectionStrings:DefaultConnection`: your SQL Server connection string.
   - `Jwt:Key`: any random string of at least 32 characters.
   - `RabbitMq:Uri`: see step 4 (use the password you choose there).
   - `Firebase:ServiceAccountPath`: set it to `firebase-service-account.json`. See step 5.
4. Start RabbitMQ:

   ```bash
   docker run -d --name rabbitmq -p 5672:5672 -p 15672:15672 -e RABBITMQ_DEFAULT_USER=al-boomeh -e RABBITMQ_DEFAULT_PASS=<choose-a-password> rabbitmq:management
   ```

   - The two `-e` values only apply the first time a container starts. If a `rabbitmq` container already exists, run `docker rm -f rabbitmq` first. **This also deletes its queues.**
   - The management UI is at `http://localhost:15672`. Log in as `al-boomeh` with the password you chose.
   - The Uri is `amqp://al-boomeh:<your-password>@localhost:5672/`. Put it in `RabbitMq:Uri` in `appsettings.json`.
5. Set up Firebase. **The API does not start without the key file.** Follow [Set up Firebase](#set-up-firebase) below.
6. Create the database:

   ```bash
   dotnet ef database update --project Al-BoomehData --startup-project Al-Boomeh
   ```

7. Fill it with data:

   ```bash
   dotnet run --project Al-BoomehData -- --reseed
   ```

8. Run the API:

   ```bash
   dotnet run --project Al-Boomeh --launch-profile http
   ```

9. Open the Swagger page in your browser and log in as the seeded Admin (see [Seeded accounts](#seeded-accounts) below).
10. Open the Hangfire dashboard in the **same browser**: `http://localhost:5155/hangfire`
    - Only an Admin's login sets the cookie, so step 9 must come first.
    - The port `5155` may differ, depending on your `launchSettings.json`.

## Set up Firebase

The app sends push notifications through Firebase Cloud Messaging. You need your own Firebase project.

### 1. Create the project

1. Open the Firebase console at https://console.firebase.google.com and sign in with your Google account.
2. Create a new project. Turn off Google Analytics; the app does not need it.
3. On the project's main page, click the Web icon `</>`, give the web app a nickname, and click **Register app**.
4. Copy the `firebaseConfig` block that Firebase shows you (from `const firebaseConfig = {` to `};`).

### 2. Get the web push key (VAPID key)

1. Click the gear icon next to **Project Overview**, then **Project settings**.
2. Open the **Cloud Messaging** tab. Under **Web configuration**, open **Web Push certificates** and click **Generate key pair**.
3. Copy the key.

### 3. Get the server's key file

1. In **Project settings**, open the **Service accounts** tab.
2. Click **Generate new private key**, then **Generate key**. Your browser downloads a JSON file.
3. Rename it to `firebase-service-account.json`.
4. Move it into the `Al-Boomeh` folder, next to `Program.cs`:

   ```
   Al-Boomeh/
   ├── Program.cs
   ├── appsettings.json
   └── firebase-service-account.json   ← here
   ```

5. Run `git status`. The file must **not** appear. It is listed in `.gitignore`:

   ```
   firebase-service-account.json
   ```

 > ⚠️ **This file is a secret.** Anyone who has it can send notifications to all of your users. Never commit it. If it ever reaches GitHub, delete the key in **Google Cloud console → IAM & Admin → Service accounts → your account → Keys**, then generate a new one and update the app to use it.

### 4. Connect the test page to your project

Open `Al-Boomeh/wwwroot/push.html`:

1. Replace the `firebaseConfig` block with the one you copied in step 1.
2. Replace the value of `vapidKey` with the key you copied in step 2.

The web config and the server key file must come from the **same** Firebase project, or pushes will not arrive.

## Seeded accounts

**Admin**
- Email: `admin@al-boomeh.com`
- Password: `123456`

**Partner**
- Email: `partner@al-boomeh.com`
- Password: `123456`

## Finding a customer OTP

When you request an OTP for a customer, the API writes it to the logs, like this:

```
SMS sent to 0780785454 The OTP : 545456
```

## Open the tracker page

1. Log in with `POST /api/Auth/login` in Swagger, and copy the access token.
2. Open your app's address with `/tracker.html` at the end, for example `http://localhost:5155/tracker.html`.
3. You see three boxes: **Token**, **Order id** and **Store id**, and two buttons: **Watch order** and **Watch store**.

## Test push notifications

Your computer must let Chrome show notifications:
- **Windows:** Settings → System → Notifications. Notifications on, Do not disturb off, Google Chrome on.
- **Mac:** System Settings → Notifications → Google Chrome → Allow notifications.

Then:

1. Log in as a customer in Swagger, and copy the access token.
2. Open your app's address with `/push.html` at the end, for example `http://localhost:5155/push.html`.
3. Paste the token, and click **Turn on notifications**. Click **Allow** when Chrome asks.
4. The page shows the device's FID and `/api/devices/register returned 200`.
5. Close `push.html`. Log in as the Admin and call `POST /api/notifications/test` with the FID, a title and a body. A notification appears.

Chrome must be running for notifications to arrive, even if its window is minimized. Push works on `http://localhost` because Chrome treats localhost as safe.
## Part 0:

### 1. The file key location and the line in .gitignore that keeps it out of git.
- The key file is in the Al-Boomeh API project folder, next to Program.cs.
- The line in .gitignore is: `firebase-service-account.json`
### 2. The output from git status :
``
λ git status
On branch day-08-notifications
Changes not staged for commit:
  (use "git add <file>..." to update what will be committed)
  (use "git restore <file>..." to discard changes in working directory)
        modified:   .gitignore

no changes added to commit (use "git add" and/or "git commit -a")
``
### 3. To delete the key of a service account:
- Open the service account in Project settings, then open the link `Manage service account permissions`. Select the key, and click the delete button.

## Part 1:

### 1. The register method:
```csharp
public async Task Register(DevicesDto devicesDto)
{
    if (!_user.UserId.HasValue)
    {
        throw new InvalidOperationException("Current user does not have a valid UserId.");
    }

    var device =await _context.PushDevices
        .Where(d=>d.InstallationId == devicesDto.InstallationId)
        .FirstOrDefaultAsync();
    if (device == null)
    {
        var newDevice = new PushDevice()
        {
            InstallationId = devicesDto.InstallationId,
            UserId = _user.UserId.Value.ToString(),
            Platform=(int)devicesDto.Platform,
            IsActive=true
        };
        await _context.PushDevices.AddAsync(newDevice);
    }
    //the lines below that move an FID to a new user 
    else
    {
        device.LastSeenAtUtc = DateTime.UtcNow;
        device.UserId= _user.UserId.Value.ToString();
        device.IsActive = true;
    }
    int rowEffected=await _context.SaveChangesAsync();
    if (rowEffected > 0)
    {
        _logger.LogInformation("Device register successfully with FID {FID}",
            devicesDto.InstallationId);
         await Task.CompletedTask;
        return;
    }

    _logger.LogWarning("Device register failed with FID {FID}",
        devicesDto.InstallationId);
    throw new Exception("Failed to register the device");
} 
```
### 2. The rows from SSMS:

- after step 8 :
1	8f9c6f46-120d-4903-b804-f0474062c4a1	test-fid-1	0	NULL	1	2026-11-26 06:20:07.3203089	NULL	0	NULL
- after step 10 : 1	046C0675-0260-4F37-9FD8-000AFB12BBB0	test-fid-1	0	2026-11-26 06:26:40.0480258	1	2026-11-26 06:20:07.3203089	2026-11-26 06:26:40.0480908	0	NULL

### 3. The status code that unregister returned in step 11:
- is 403 Forbidden

## Part 2 first push notification:
### 1.lines that push.html wrote in step 8:
Installation ID (FID): c1uGV5w64qeWxCZBTxePmR

2:11:37 AM — Firebase gave this browser its FID
2:11:38 AM — /api/devices/register returned 200
### 2.SendToUserAsync method:
```csharp
public async Task  SendToUserAsync(Guid userId, string title, string body)
{
    

    var devices = await _devicesService.LoadActiveDevices(userId);

    if (devices==null ||devices.Count == 0)
    {
        _logger.LogInformation("User {UserId} has no active devices, skipping push", userId);
        return;   
    }

    foreach (var device in devices)
    {
        try
        {
            await SendToDeviceAsync(device.InstallationId, title, body);

        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Push to device {FID} failed", device.InstallationId);
        }
    }
}
```
### 3.Why each one is right for its own job:
In Day 8, we used a work queue because sending a notification through Firebase is a task that must happen only once. If each copy of the app had its own queue and we were running three copies, the user would receive three notifications for the same order.

In Day 7, we used a separate queue for each copy of the app because each user is connected to one specific copy, and that user's connection exists only in that copy's memory. If we used a shared queue, the message would go to just one copy, chosen arbitrarily. It might go to Instance A while the user is connected to Instance B, so the user would receive nothing.
### 4. Whose connection carries it:
Our server never talks to the device directly. It sends the notification request to Firebase (FCM), and FCM delivers it over a persistent connection that the device's operating system keeps open, not our app. That is why the notification arrives even when the app is closed.


## Part 3  Who is connected right now:

### .1
- 1	8f9c6f46-120d-4903-b804-f0474062c4a1	1A84xhxbp-jzovuoQ1eOBw	https://localhost:7027;http://localhost:5155	2026-12-17 01:08:38.6761830

### .2
 Customer A had **2 rows**.
   Each tracker tab creates its own `HubConnection`, so SignalR calls
   `OnConnectedAsync` once per tab. Both rows share the same `UserId`
   and `CopyName`, but each has a different `ConnectionId`.
   Both connections join the same `user-{id}` group, so a message sent
   to that group reaches both tabs. When one tab closes, only its row is
   deleted (by `ConnectionId`), so the user still counts as online while
   any row remains.

## Part 4 The router:

### 1.
```csharp
  public async Task NotifyAsync(string userId, NotificationKind kind, string title, string body)
  {
      if (await _connection.IsConnectedAsync(userId))
      {
          await _socketSender.SendToUserAsync(userId, title, body);
      }
      else
      {
          await _pushSender.SendToUserAsync(Guid.Parse(userId), title, body);
      }
  }
  ```
### 2.

   Status: Preparing
12:10:05 PM — connected
12:10:05 PM — watching order 300056
12:10:05 PM — loaded status Accepted
12:11:01 PM — order 300056 is now Preparing
12:11:01 PM — notification: Order update — Order 300056 is now Preparing

### 3.
- 1. the socket , because it needs constant updates, and using push would cost a lot.

- 2. the push , because there won't be any connection in the first place, so we'll use push to deliver the notifications.

- 3. the push , keeping 50,000 connections open with a socket would be very expensive, because a socket costs for every connected user, every minute, even when nothing happens, while push only costs per message seny so we used push instead.

- 4. the socket, because the Partner's screen is open all day and needs every new order at once. It is a few users who need updates all the time, which is what a socket is for. A push would show a pop-up, but it would not update the screen.

- 5. the socket , The customer already sees the update on the open page through the socket.
A push for the same update would be a duplicate: annoying for the customer
and a cost with no benefit.

## Part 5 When the list of connections is wrong:

### 1.
5	8f9c6f46-120d-4903-b804-f0474062c4a1	4whsypg9VODJet8Y-LJ9HQ	https://localhost:7027;http://localhost:5155	2026-12-17 03:21:46.1607967

### 2. 
Before the fix, customer A received nothing after the app was restarted. After the fix, customer A received a pop-up with the new order status.

### 3. 
```csharp
  case ConnectionState.Unsure:
      await _pushSender.SendToUserAsync(Guid.Parse(userId), title, body);
      await _socketSender.SendToUserAsync(userId, title, body);
      break;
    ```
    ```csharp
    public async Task<ConnectionState> GetStateAsync(string userId)
{
    var newestSeen = await _context.UserConnections
        .Where(c => c.UserId == userId)
        .OrderByDescending(c => c.LastSeenAtUtc)
        .Select(c => (DateTime?)c.LastSeenAtUtc)
        .FirstOrDefaultAsync();

    if (newestSeen is null) return ConnectionState.NotConnected;

    var age = DateTime.UtcNow - newestSeen.Value;

    if (age < TimeSpan.FromSeconds(45)) return ConnectionState.Connected;
    if (age < TimeSpan.FromMinutes(2)) return ConnectionState.Unsure;

    return ConnectionState.NotConnected;
}
```
### 4.
In the Unsure case, the customer can accept getting a notification while the order page is open, so I chose to send both, to make sure the notification is not lost. Also, if we chose the first option, the customer might get upset because they wouldn't know the driver had arrived. With the second option, they might think something is wrong with the app, because a notification arrives but the page doesn't update.

### 5.
The state depends on the age of the newest `LastSeenAtUtc`. When the copy
dies, that age is between 0 and 30 seconds, because the last heartbeat
happened somewhere in the last 30 seconds.

- **Connected:** from the crash until 15–45 seconds after it
  (45 s if the copy died right after a heartbeat, 15 s if it died just
  before the next one).
- **Unsure:** always 75 seconds long (120 − 45). It starts 15–45 seconds
  after the crash and ends 90–120 seconds after it.
- **NotConnected:** from 90–120 seconds after the crash, until the customer
  opens the page again and connects to a live copy, which adds a new fresh row.

The old row stays in the table, because `OnDisconnectedAsync` never ran,
but the router ignores it once it is older than 2 minutes.

## Part 6 Never send the same notification twice:

### 1. 
In step 4, the notifications arrived more than once, which was annoying. In step 7, the notification arrived only once.

### 2.
- **Notify first, save second:** if the app dies in between, the message
  comes back and the customer gets the notification twice. This is a small
  annoyance, and the customer can forgive it.

- **Save first, notify second:** if the app dies in between, the row says the
  message was handled, so the notification is never sent. It is lost.

- **I keep notify first, save second,** because a duplicate is better than
  a lost notification.


### 3.
The difference is that "exactly once" means the message arrives once in every case and is never repeated. "We never decide to send twice" means our code never chooses to send it twice, but it can still arrive twice because of the service provider.

## Part 7  Devices that are gone forever:

### 1.
**Error:** `FirebaseMessagingException` with
`MessagingErrorCode == MessagingErrorCode.Unregistered`
(the FCM error `UNREGISTERED`, HTTP 404).

**Page:** https://firebase.google.com/docs/cloud-messaging/error-codes

### 2.
```csharp
 catch (FirebaseMessagingException ex)
                  when (ex.MessagingErrorCode == MessagingErrorCode.Unregistered)
 {
    await _devicesService.DeactivateAsync(device.InstallationId);
 }
 ```

`DeactivateAsync` has no user check, because it runs inside the consumer, where there is no logged-in user. The `Unregister` endpoint keeps its owner check.
### 3.

These rows are from a new run, after the fix.

After step 6, `IsActive` is `0`. The consumer called `DeactivateAsync` for the dead FID, so the device was turned off.

6	8f9c6f46-120d-4903-b804-f0474062c4a1	c1uGV5w64qeWxCZBTxePmR	0	2026-12-18 02:10:18.3704027	0	2026-12-14 22:18:39.8534618	2026-12-21 01:15:09.2446771	0	NULL

After step 9, `IsActive` is `1`, and `LastSeenAtUtc` has the new time, 01:15:56. The device registered again, so it is active.

6	8f9c6f46-120d-4903-b804-f0474062c4a1	c1uGV5w64qeWxCZBTxePmR	0	2026-12-21 01:15:56.5154924	1	2026-12-14 22:18:39.8534618	2026-12-21 01:15:56.5161279	0	NULL

### 4.
- **Permanent treated as temporary:** we keep retrying a dead FID that will
  never work. This wastes time and resources, can block the queue, and dead
  FIDs pile up in the database.
- **Temporary treated as permanent:** during a short Firebase outage, we delete
  FIDs that were still valid. Many customers stop getting notifications at
  once, with no error, until they open the app again.
  
## Part 8 Marketing and quiet hours:

### 1.
```csharp
public async Task<bool> IsAllowMarketingNotifications(int customerId)
{
    var customer = await _context.Customers
        .Where(c => c.Id == customerId)
        .Select(c => new
        {
            c.TimeZoneId,
            c.MarketingAllowed
        }).FirstOrDefaultAsync();
    if (customer == null) throw new NotFoundException("No customer found");


    if (!customer.MarketingAllowed) return false;

    DateTime utcNow = DateTime.UtcNow;

    var start = new TimeOnly(22, 0);
    var end = new TimeOnly(8, 0);

    if (!string.IsNullOrEmpty(customer.TimeZoneId)&&TimeZoneInfo.TryFindSystemTimeZoneById(customer.TimeZoneId, out var tz) )
    {
        DateTime customerLocal = TimeZoneInfo.ConvertTimeFromUtc(utcNow, tz);

        var customerTime = TimeOnly.FromDateTime(customerLocal);

        if (customerTime >= start || customerTime < end)
        {
            return false;
        }
    }
    else
    {
        _logger.LogWarning("Failed to process the TimeZoneId {Id}",customer.TimeZoneId);
        return false;
    }

        return true;

}
```
### 2.
I used two time zones:

Customer A: Asia/Tokyo. Their local time was 23:42, which is inside quiet hours, so no marketing notification was sent.
Customer B: Asia/Amman. Their local time was 17:42, which is outside quiet hours, so the marketing notification was sent.

### 3.
Asia/Amman: 20:00 UTC + 3 = 23:00 local → 23:00 ≥ 22:00 → quiet hours, yes
Europe/London: 20:00 UTC + 0 = 20:00 local (winter, GMT) → not ≥ 22:00 and not < 08:00 → quiet hours, no

### 4.
One row from `GET /api/Customers/GetCustomers?pageNumber=1&pageSize=10`, called as the Admin:

```json
{
    "id": 1,
    "firstName": "Alivia",
    "lastName": "Bosco",
    "userId": "9777B14C-E176-4751-B536-AD6F785B6D88",
    "marketingAllowed": false,
    "orderCount": 4,
    "lastOrderDateUtc": "2026-09-27T01:10:36.1106264"
}
```

The SSMS query that checks it:

```sql
SELECT COUNT(*) AS OrderCount,
       MAX(PlacedAtUtc) AS LastOrderDateUtc
FROM [Order]
WHERE CustomerID = 1
  AND IsDeleted = 0;
```

The result:

| OrderCount | LastOrderDateUtc |
|---|---|
| 4 | 2026-09-27 01:10:36.1106264 |

Both values match the row. Called as customer A, the endpoint answers 403.

## Part 9 :

### 1.
1. You never know that it arrived

What the customer sees: Nothing. The push never arrives, and the customer does not know they missed it. Our server also thinks it was delivered, because Firebase said "sent".
What our app does to stay correct: When the customer opens the order page, the app loads the order status from the server's database, not from the push. So if the push is lost, the status is still correct.

2. It can come late

What the customer sees: An old message. For example, the order page already says "Preparing", and then a push arrives saying "Your order was accepted". This can confuse the customer.
What our app does to stay correct: The order page does not change because of the push. It always loads the status from the server. If the customer taps the late push, it opens the order page, which shows the real, current status.

3. The person can turn it off

What the customer sees: No pushes at all. This is the customer's choice. Our server is never told, so it keeps sending, and Firebase still says "sent".
What our app does to stay correct: Nothing depends on the push. When the customer opens the app, the order page loads the current status from the server, so they still see the truth.

4. Your Chrome test does not prove the phone case

What the customer sees: Chrome was running during my test, so the push arrived. On a real phone the app can be fully closed, and the push may arrive late or not at all. The customer may get nothing.
What our app does to stay correct: We do not trust the Chrome test alone; we must test on a real phone with the app fully closed. And even if the push does not arrive, the order page still loads the real status from the server when the customer opens the app.

### 2.
1. What does OneSignal do that Firebase does not?

Firebase only delivers the push. My code does everything else.

OneSignal delivers the push too, and it also:

Saves users and their devices for me.
Sends to groups of users.
Sends at the right time in each user's time zone.
Sends email and SMS, not only push.
Gives the marketing team a dashboard to send messages without a developer.

2.   Which tables would I not need?
The PushDevice table. It only exists to link device tokens to users. OneSignal stores each user's devices for me, so I would not need it.

3. 3. If I had to leave OneSignal in one week, what would I rebuild?

The quiet hours check.
The device table, then fill it with data exported from the OneSignal dashboard.
The MarketingAllowed and TimeZoneId fields on the customer, because OneSignal kept them as tags.
A marketing endpoint, and tell the team to use it instead of the OneSignal dashboard.
Ask customers to update the app, so their phones register with Firebase.

The code can be done in a week. The hard part is number 5: I cannot control when customers update the app, and some exported tokens will not work until they do.

## The hardest thing today

Part 2 was the hardest. I had to trace the code more than once and check the consumer carefully, because the whole task was built on it. If I misunderstood how the consumer worked, everything after it would be wrong.
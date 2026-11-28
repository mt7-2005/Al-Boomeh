self.addEventListener('push', event => {
    const message = event.data.json();
    const title = message.notification.title;

    event.waitUntil(self.registration.showNotification(title, message.notification));
});

self.addEventListener('notificationclick', event => {
    event.notification.close();
    event.waitUntil(clients.openWindow('/tracker.html'));
});

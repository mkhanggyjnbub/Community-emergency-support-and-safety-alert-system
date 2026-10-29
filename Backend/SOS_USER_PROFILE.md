# SOS victim profile popup

`GET /api/profile/sos/{sosId}?notificationId={notificationId}` requires an authenticated session.
It returns only `userId`, `fullName`, `avatarUrl`, `role`, `address`, `isVerified`, and `status`.
The victim is resolved from the SOS record; clients cannot choose an unrelated user ID.

Access is permitted to the requester, the recipient of a matching visible, unexpired SOS
notification, or a viewer authorized by the existing active-SOS map visibility rules.
Unknown and unauthorized records both return not found. Notification reads do not mark
the notification as read or otherwise change data through this endpoint.

Names and addresses are returned exactly as stored. English UI labels do not translate
user data. Customer displays as User, Supporter as Supporter. Status is account status,
not online presence: Active is green, Inactive is gray, Suspended is red.
Verified follows the existing account-management convention: at least one eKYC record
with status `approved`. Email verification does not count as identity verification.

Web: open notification details and click the victim avatar/name; clicking a victim name
in an SOS map popup opens the same component. Mobile: the SOS notification detail has
the same avatar/name trigger. Missing/failed avatars use local initials. The popup supports
loading, error/retry, close, and small screens. No email, phone, DOB, credentials, or eKYC
documents are exposed in the popup response. No schema change is required.

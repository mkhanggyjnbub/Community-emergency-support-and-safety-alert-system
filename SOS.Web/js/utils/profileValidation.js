export function validateProfileAvatar(file) {
  if (!file) return;
  if (!/\.(jpe?g|png)$/i.test(file.name) || (file.type && !['image/jpeg', 'image/jpg', 'image/png'].includes(file.type))) {
    throw new Error('Please select a JPG, JPEG or PNG image.');
  }
  if (!file.size || file.size > 5 * 1024 * 1024) throw new Error('Avatar must be no larger than 5 MB and cannot be empty.');
}

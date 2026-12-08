export function distanceMeters(first, second) {
  const latitude1 = Number(first.latitude);
  const longitude1 = Number(first.longitude);
  const latitude2 = Number(second.latitude);
  const longitude2 = Number(second.longitude);
  if (![latitude1, longitude1, latitude2, longitude2].every(Number.isFinite)) return Infinity;
  const radians = (value) => value * Math.PI / 180;
  const latitudeDelta = radians(latitude2 - latitude1);
  const longitudeDelta = radians(longitude2 - longitude1);
  const a = Math.sin(latitudeDelta / 2) ** 2
    + Math.cos(radians(latitude1)) * Math.cos(radians(latitude2))
    * Math.sin(longitudeDelta / 2) ** 2;
  return 6_371_000 * 2 * Math.atan2(Math.sqrt(a), Math.sqrt(1 - a));
}

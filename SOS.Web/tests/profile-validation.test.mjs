import { expect, test } from 'vitest';
import { validateProfileAvatar } from '../js/utils/profileValidation.js';
test('UT071-01 profile avatar accepts JPEG/PNG up to exactly 5 MB', () => {
  for (const [name,type] of [['photo.JPG','image/jpeg'],['photo.jpeg','image/jpeg'],['photo.png','image/png'],['photo.jpg','']]) {
    expect(() => validateProfileAvatar({name,type,size:5*1024*1024})).not.toThrow();
  }
});
test('UT071-02 profile avatar rejects an unsupported extension', () => {
  expect(() => validateProfileAvatar({name:'a.gif',type:'image/gif',size:20}))
    .toThrow('Please select a JPG, JPEG or PNG image.');
});
test('UT071-03 profile avatar rejects a supported extension with a mismatched MIME type', () => {
  expect(() => validateProfileAvatar({name:'a.png',type:'image/svg+xml',size:20}))
    .toThrow('Please select a JPG, JPEG or PNG image.');
});
test('UT071-04 profile avatar rejects an empty image', () => {
  expect(() => validateProfileAvatar({name:'a.png',type:'image/png',size:0}))
    .toThrow('Avatar must be no larger than 5 MB and cannot be empty.');
});
test('UT071-05 profile avatar rejects a file above the 5 MB boundary', () => {
  expect(() => validateProfileAvatar({name:'a.jpg',type:'image/jpeg',size:5*1024*1024+1}))
    .toThrow('Avatar must be no larger than 5 MB and cannot be empty.');
});
test('UT071-06 profile avatar treats a missing optional file as no change', () => {
  expect(() => validateProfileAvatar(null)).not.toThrow();
});

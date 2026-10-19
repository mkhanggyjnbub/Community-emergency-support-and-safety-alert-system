import test from 'node:test';
import assert from 'node:assert/strict';
import { validateProfileAvatar } from '../js/utils/profileValidation.js';
test('profile avatar accepts JPEG/PNG up to exactly 5 MB', () => {
  for (const [name,type] of [['photo.JPG','image/jpeg'],['photo.jpeg','image/jpeg'],['photo.png','image/png']]) {
    assert.doesNotThrow(() => validateProfileAvatar({name,type,size:5*1024*1024}));
  }
});
test('profile avatar rejects unsupported types, empty images and over 5 MB', () => {
  for (const file of [{name:'a.gif',type:'image/gif',size:20},{name:'a.png',type:'image/svg+xml',size:20},{name:'a.png',type:'image/png',size:0},{name:'a.jpg',type:'image/jpeg',size:5*1024*1024+1}]) {
    assert.throws(() => validateProfileAvatar(file));
  }
});

import { reportCaseTitle, reportEach } from "./unitCaseTitles.mjs";
const reportTitles = {
  "[UT071-01] UpdateProfile_ValidAvatarAtFiveMegabytes_AcceptsFile": "[UT071-01] ValidateProfileAvatar_ValidAvatarAtFiveMegabytes_AcceptsFile",
  "[UT071-02] UpdateProfile_UnsupportedAvatarExtension_RejectsFile": "[UT071-02] ValidateProfileAvatar_UnsupportedAvatarExtension_RejectsFile",
  "[UT071-03] UpdateProfile_MismatchedAvatarMime_RejectsFile": "[UT071-03] ValidateProfileAvatar_MismatchedAvatarMime_RejectsFile",
  "[UT071-04] UpdateProfile_EmptyAvatar_RejectsFile": "[UT071-04] ValidateProfileAvatar_EmptyAvatar_RejectsFile",
  "[UT071-05] UpdateProfile_AvatarAboveFiveMegabytes_RejectsFile": "[UT071-05] ValidateProfileAvatar_AvatarAboveFiveMegabytes_RejectsFile",
  "[UT071-06] UpdateProfile_NoNewAvatar_PreservesCurrentImage": "[UT071-06] ValidateProfileAvatar_NoNewAvatar_PreservesCurrentImage"
};

import { expect, test } from 'vitest';
import { validateProfileAvatar } from '../js/utils/profileValidation.js';
// Mục đích: xác minh UpdateProfile_ValidAvatarAtFiveMegabytes_AcceptsFile khi ảnh JPEG/PNG đúng giới hạn 5 MB.
// Arrange: ảnh JPEG/PNG đúng giới hạn 5 MB. Act: kiểm tra avatar. Assert: không báo lỗi.
test(reportCaseTitle('[UT071-01] UpdateProfile_ValidAvatarAtFiveMegabytes_AcceptsFile', reportTitles), () => {
  for (const [name,type] of [['photo.JPG','image/jpeg'],['photo.jpeg','image/jpeg'],['photo.png','image/png'],['photo.jpg','']]) {
    expect(() => validateProfileAvatar({name,type,size:5*1024*1024})).not.toThrow();
  }
});
// Mục đích: xác minh UpdateProfile_UnsupportedAvatarExtension_RejectsFile khi ảnh GIF.
// Arrange: ảnh GIF. Act: kiểm tra avatar. Assert: từ chối định dạng.
test(reportCaseTitle('[UT071-02] UpdateProfile_UnsupportedAvatarExtension_RejectsFile', reportTitles), () => {
  expect(() => validateProfileAvatar({name:'a.gif',type:'image/gif',size:20}))
    .toThrow('Please select a JPG, JPEG or PNG image.');
});
// Mục đích: xác minh UpdateProfile_MismatchedAvatarMime_RejectsFile khi đuôi PNG nhưng MIME SVG.
// Arrange: đuôi PNG nhưng MIME SVG. Act: kiểm tra avatar. Assert: từ chối định dạng.
test(reportCaseTitle('[UT071-03] UpdateProfile_MismatchedAvatarMime_RejectsFile', reportTitles), () => {
  expect(() => validateProfileAvatar({name:'a.png',type:'image/svg+xml',size:20}))
    .toThrow('Please select a JPG, JPEG or PNG image.');
});
// Mục đích: xác minh UpdateProfile_EmptyAvatar_RejectsFile khi ảnh 0 byte.
// Arrange: ảnh 0 byte. Act: kiểm tra avatar. Assert: từ chối ảnh rỗng.
test(reportCaseTitle('[UT071-04] UpdateProfile_EmptyAvatar_RejectsFile', reportTitles), () => {
  expect(() => validateProfileAvatar({name:'a.png',type:'image/png',size:0}))
    .toThrow('Avatar must be no larger than 5 MB and cannot be empty.');
});
// Mục đích: xác minh UpdateProfile_AvatarAboveFiveMegabytes_RejectsFile khi ảnh vượt 5 MB một byte.
// Arrange: ảnh vượt 5 MB một byte. Act: kiểm tra avatar. Assert: từ chối ảnh quá lớn.
test(reportCaseTitle('[UT071-05] UpdateProfile_AvatarAboveFiveMegabytes_RejectsFile', reportTitles), () => {
  expect(() => validateProfileAvatar({name:'a.jpg',type:'image/jpeg',size:5*1024*1024+1}))
    .toThrow('Avatar must be no larger than 5 MB and cannot be empty.');
});
// Mục đích: xác minh UpdateProfile_NoNewAvatar_PreservesCurrentImage khi không chọn ảnh mới.
// Arrange: không chọn ảnh mới. Act: kiểm tra avatar. Assert: không phát sinh lỗi.
test(reportCaseTitle('[UT071-06] UpdateProfile_NoNewAvatar_PreservesCurrentImage', reportTitles), () => {
  expect(() => validateProfileAvatar(null)).not.toThrow();
});

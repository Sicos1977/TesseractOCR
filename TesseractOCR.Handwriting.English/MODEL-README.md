# Bundled models

Both models are PP-OCRv5 mobile models by the [PaddleOCR](https://github.com/PaddlePaddle/PaddleOCR) authors, licensed under the [Apache License 2.0](https://www.apache.org/licenses/LICENSE-2.0).

| File | Model | Obtained from | SHA-256 |
| --- | --- | --- | --- |
| `rec.onnx` | `en_PP-OCRv5_mobile_rec`, official ONNX export | [NuGet `Sdcb.SimdPaddleOCR.Models.EnglishV5` 1.0.1](https://www.nuget.org/packages/Sdcb.SimdPaddleOCR.Models.EnglishV5/1.0.1), originally [PaddlePaddle/en_PP-OCRv5_mobile_rec_onnx](https://huggingface.co/PaddlePaddle/en_PP-OCRv5_mobile_rec_onnx) | `B5F833DFC5D0EB71DA397B4EFA06EBEEE9B431B690A47D6AF40D77D8EABC557F` |
| `dict.txt` | Dictionary of `rec.onnx` (436 entries) | Same package | `E025A66D31F327BA0C232E03F407AE8D105E1E709E7CCB3F408AA778C24E70D6` |
| `det.onnx` | `PP-OCRv5_mobile_det` | NuGet `RapidOcrNet` 4.2.0 (`ch_PP-OCRv5_mobile_det.onnx`) | `4D97C44A20D30A81AAD087D6A396B08F786C4635742AFC391F6621F5C6AE78AE` |

`det.onnx` only locates text lines and is language independent.